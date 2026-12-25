using System.Buffers;
using System.Net.Sockets;
using System.Reflection;
using System.Threading.Channels;
using EdenBackend.Card;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Core.Sockets;
using EdenBackend.InGame;
using EdenBackend.InGame.Utils;
using EdenBackend.OutGame;
using EdenBackend.Players;

namespace EdenBackend.Tests;

/// <summary>
/// 네트워크 없이 도는 방. 6명이 게임을 시작한 상태로 만들어진다. (플레이어 Id 는 1 ~ 6)
///
/// 이벤트를 큐에 넣지 않고 바로 처리시키므로 결과가 즉시 나오고, 시간은 Tick 으로만 흐른다.
/// 보낸 패킷은 연결되지 않은 세션에 쌓이고, Received 로 꺼내 본다.
/// 직업과 손패는 무작위라, 테스트에서 필요한 값으로 바꿔 놓고 쓴다.
/// </summary>
public sealed class TestRoom : IDisposable
{
    private const int PlayerCount = 6;
    private const int MaxTicks = 1000; // 페이즈가 바뀌지 않을 때 무한 반복하지 않도록

    private static readonly PacketRegistry Registry = CreateRegistry();

    private readonly List<Socket> _sockets = [];
    private readonly Dictionary<uint, Player> _players = [];
    private readonly Dictionary<uint, List<IPacket>> _received = [];
    private readonly Action<RoomEvent> _handle;
    private readonly Dictionary<uint, InGamePlayer> _gamePlayers;
    private uint _nextCardId = 1_000_000; // 방이 만든 카드의 ID 와 겹치지 않게

    public TestRoom()
    {
        var outGame = new OutGameWorld(new RoomTimer()); // Start 하지 않는다. 방이 보내는 이벤트를 받기만 한다
        for (uint id = 1; id <= PlayerCount; id++)
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            _sockets.Add(socket);
            var session = new Session(id, socket, new ServerOptions { Port = 0, MaxSessions = 1 }, Registry, new PacketQueue(), _ => { });
            _players[id] = new Player(id, session, outGame);
            _received[id] = [];
        }

        var owner = _players[1];
        var roles = new SpecialRole { mafiaCount = 1, policeCount = 1, doctorCount = 1 };
        var room = new Room(1, "test", PlayerCount, roles, null, owner, 1, ProfileOf(owner), outGame);
        _handle = typeof(Room).GetMethod("OnEvent", BindingFlags.Instance | BindingFlags.NonPublic)!
            .CreateDelegate<Action<RoomEvent>>(room);
        _gamePlayers = (Dictionary<uint, InGamePlayer>)typeof(Room)
            .GetField("_gamePlayers", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;

        _handle(new RoomEvent.Created());
        foreach (var player in _players.Values.Where(p => p != owner))
        {
            _handle(new RoomEvent.Join(player, 1, ProfileOf(player), null));
            Send(player.Id, new ReadyRequest { isReady = true });
        }
        Send(owner.Id, new StartGameRequest { roomId = 1 });
        Assert.Equal(PlayerCount, _gamePlayers.Count);
    }

    public InGamePlayer this[uint id] => _gamePlayers[id];

    /// <summary>
    /// 첫날 밤으로 넘긴다. 전원 시민에 손패가 빈 상태로 만들어, 테스트가 정한 것만 결과에 영향을 주게 한다.
    /// </summary>
    public static TestRoom AtNight()
    {
        var room = new TestRoom();
        room.TickUntil<NightStartedNotification>();
        foreach (var player in room._gamePlayers.Values)
        {
            player.Job = PlayerJob.CITIZEN;
            player.Cards.Clear();
        }
        return room;
    }

    public void Send(uint playerId, IPacket packet) =>
        _handle(new RoomEvent.PlayerPacket(_players[playerId], packet));

    /// <summary>카드 한 장을 손패에 넣고 그 InstanceId 를 돌려준다.</summary>
    public uint GiveCard(uint playerId, CardId cardId)
    {
        var card = new CardManager().CreateCard(cardId);
        card.InstanceId = _nextCardId++;
        this[playerId].Cards.Add(card);
        return card.InstanceId;
    }

    /// <summary>카드를 쥐여 주고 바로 밤 카드로 제출한다.</summary>
    public void SubmitAtNight(uint playerId, CardId cardId, uint targetId = 0) =>
        Send(playerId, new UseCardNightRequest
        {
            cardDatas = [new CardData { cardInstanceId = GiveCard(playerId, cardId), targetPlayerId = targetId }],
        });

    /// <summary>아직 제출하지 않은 사람은 모두 안 내는 것으로 하고 밤을 끝낸다. 밤 결과를 돌려준다.</summary>
    public NightResultNotification EndNight()
    {
        foreach (uint id in _players.Keys)
            Send(id, new UseNoCardNightRequest()); // 이미 낸 사람의 것은 방이 무시한다
        return Assert.Single(Received<NightResultNotification>(1));
    }

    /// <summary>이 패킷이 올 때까지 시간을 보낸다.</summary>
    public void TickUntil<T>() where T : IPacket
    {
        int before = Received<T>(1).Count;
        for (int i = 0; i < MaxTicks; i++)
        {
            _handle(new RoomEvent.Tick());
            if (Received<T>(1).Count > before)
                return;
        }
        Assert.Fail($"{typeof(T).Name} was not sent within {MaxTicks} ticks");
    }

    /// <summary>이 플레이어가 지금까지 받은 T 패킷 전부.</summary>
    public IReadOnlyList<T> Received<T>(uint playerId) where T : IPacket
    {
        var channel = (Channel<byte[]>)typeof(Session)
            .GetField("_sendChannel", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(_players[playerId].Session)!;
        while (channel.Reader.TryRead(out byte[]? frame))
        {
            var buffer = new ReadOnlySequence<byte>(frame);
            Assert.True(PacketHeader.TryReadFrame(ref buffer, ushort.MaxValue, out ushort id, out var target, out var body));
            _received[playerId].Add(Registry.Deserialize(id, target, body));
        }
        return _received[playerId].OfType<T>().ToArray();
    }

    public void Dispose()
    {
        foreach (var socket in _sockets)
            socket.Dispose();
    }

    private static MemberProfile ProfileOf(Player player) => new($"player{player.Id}", 1, 1, 0);

    private static PacketRegistry CreateRegistry()
    {
        var registry = new PacketRegistry();
        registry.Init();
        return registry;
    }
}
