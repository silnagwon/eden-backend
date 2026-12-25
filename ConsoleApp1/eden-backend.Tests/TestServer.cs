using System.Buffers;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Core.Dto.Response;
using EdenBackend.Core.Sockets;
using EdenBackend.InGame.Utils;
using EdenBackend.OutGame;
using EdenBackend.Players;

namespace EdenBackend.Tests;

/// <summary>
/// 로컬의 빈 포트에 띄운 실제 서버. 클라이언트도 실제 소켓으로 붙는다.
/// 게임 시간이 흐를 필요가 없는 테스트용이라 RoomTimer 는 돌리지 않는다. (게임 규칙은 TestRoom 으로 확인한다)
/// </summary>
public sealed class TestServer : IDisposable
{
    private readonly RoomTimer _roomTimer = new();
    private readonly List<TestClient> _clients = [];

    public SocketManager Sockets { get; }
    public OutGameWorld OutGame { get; }
    public int Port { get; }

    public TestServer(ServerOptions? options = null)
    {
        var registry = new PacketRegistry();
        registry.Init();
        OutGame = new OutGameWorld(_roomTimer);
        OutGame.Start();
        Sockets = new SocketManager(options ?? new ServerOptions { Port = 0 }, registry, new PlayerNetHandler(OutGame));
        Sockets.Start();

        var listener = (Socket)typeof(SocketManager)
            .GetField("_listener", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(Sockets)!;
        Port = ((IPEndPoint)listener.LocalEndPoint!).Port;
    }

    public async Task<TestClient> Connect()
    {
        var client = await TestClient.Connect(Port);
        _clients.Add(client);
        return client;
    }

    /// <summary>접속하고 닉네임까지 정한 클라이언트.</summary>
    public async Task<TestClient> Login(string nickname)
    {
        var client = await Connect();
        var response = await client.Request<SetNicknameResponse>(new SetNicknameRequest { nickname = nickname });
        Assert.Equal(Result.Ok, response.result);
        client.PlayerId = response.playerId;
        return client;
    }

    public static CreateRoomRequest RoomRequest(string name = "room", uint maxPlayers = 6, uint mafia = 1, string? password = null) => new()
    {
        roomName = name,
        maxPlayers = maxPlayers,
        specialRole = new SpecialRole { mafiaCount = mafia, policeCount = 1, doctorCount = 1 },
        password = password,
    };

    /// <summary>count 명이 들어 있는 방. 첫 번째가 방장이다.</summary>
    public async Task<(uint RoomId, TestClient[] Members)> CreateRoom(int count = 1, uint maxPlayers = 6)
    {
        var owner = await Login("p1");
        var created = await owner.Request<CreateRoomResponse>(RoomRequest(maxPlayers: maxPlayers));
        Assert.Equal(Result.Ok, created.result);

        var members = new List<TestClient> { owner };
        for (int i = 2; i <= count; i++)
        {
            var member = await Login($"p{i}");
            var joined = await member.Request<JoinRoomResponse>(new JoinRoomRequest { roomId = created.roomId });
            Assert.Equal(Result.Ok, joined.result);
            members.Add(member);
        }
        return (created.roomId, members.ToArray());
    }

    /// <summary>6명이 게임 중인 방. 로비에도 게임 중으로 반영된 뒤에 돌아온다.</summary>
    public async Task<(uint RoomId, TestClient[] Members)> StartGame()
    {
        var (roomId, members) = await CreateRoom(6);
        foreach (var member in members[1..])
            Assert.Equal(Result.Ok, (await member.Request<ReadyResponse>(new ReadyRequest { isReady = true })).result);
        Assert.Equal(Result.Ok, (await members[0].Request<StartGameResponse>(new StartGameRequest { roomId = roomId })).result);
        foreach (var member in members)
            await member.Next<RoomStateNotification>(s => s.isPlaying);
        return (roomId, members);
    }

    public void Dispose()
    {
        foreach (var client in _clients)
            client.Dispose();
        Sockets.Dispose();
        OutGame.Dispose();
        _roomTimer.Dispose();
    }
}

/// <summary>테스트용 클라이언트. 기다리는 패킷이 제한 시간 안에 오지 않으면 테스트가 실패한다.</summary>
public sealed class TestClient : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly PacketRegistry Registry = CreateRegistry();

    private readonly TcpClient _tcp = new();
    private byte[] _buffer = [];

    public uint PlayerId { get; set; }

    public static async Task<TestClient> Connect(int port)
    {
        var client = new TestClient();
        using var cts = new CancellationTokenSource(Timeout);
        try
        {
            await client._tcp.ConnectAsync(IPAddress.Loopback, port, cts.Token);
        }
        catch
        {
            client.Dispose();
            throw;
        }
        return client;
    }

    public static byte[] Frame(IPacket packet) => Registry.Serialize(packet);

    public Task Send(IPacket packet) => SendRaw(Frame(packet));

    public async Task SendRaw(params byte[][] chunks) =>
        await _tcp.GetStream().WriteAsync(chunks.SelectMany(c => c).ToArray());

    /// <summary>보내고 T 응답을 기다린다.</summary>
    public async Task<T> Request<T>(IPacket request) where T : class, IPacket
    {
        await Send(request);
        return await Next<T>();
    }

    /// <summary>조건에 맞는 다음 T 패킷. 그 앞의 다른 패킷은 버린다.</summary>
    public async Task<T> Next<T>(Func<T, bool>? match = null) where T : class, IPacket
    {
        using var cts = new CancellationTokenSource(Timeout);
        try
        {
            while (await Read(cts.Token) is { } packet)
                if (packet is T result && (match == null || match(result)))
                    return result;
        }
        catch (OperationCanceledException)
        {
            Assert.Fail($"{typeof(T).Name} did not arrive in time");
        }

        Assert.Fail($"disconnected while waiting for {typeof(T).Name}");
        return null!;
    }

    /// <summary>서버가 연결을 끊을 때까지 기다리고, 그동안 온 패킷을 돌려준다.</summary>
    public async Task<List<IPacket>> WaitClosed()
    {
        var packets = new List<IPacket>();
        using var cts = new CancellationTokenSource(Timeout);
        try
        {
            while (await Read(cts.Token) is { } packet)
                packets.Add(packet);
        }
        catch (OperationCanceledException)
        {
            Assert.Fail("the server did not close the connection in time");
        }
        return packets;
    }

    /// <summary>연결이 살아 있고 서버가 답하는지.</summary>
    public Task AssertAlive() => Request<HeartbeatResponse>(new HeartbeatRequest());

    /// <summary>패킷 하나. 연결이 끊겼으면 null.</summary>
    private async Task<IPacket?> Read(CancellationToken ct)
    {
        var chunk = new byte[8192];
        while (true)
        {
            var sequence = new ReadOnlySequence<byte>(_buffer);
            if (PacketHeader.TryReadFrame(ref sequence, ushort.MaxValue, out ushort id, out var target, out var body))
            {
                var packet = Registry.Deserialize(id, target, body);
                _buffer = sequence.ToArray();
                return packet;
            }

            int read;
            try
            {
                read = await _tcp.GetStream().ReadAsync(chunk, ct);
            }
            catch (IOException)
            {
                return null; // 상대가 연결을 강제로 끊음 (RST)
            }
            if (read == 0)
                return null;
            _buffer = [.. _buffer, .. chunk.AsSpan(0, read)];
        }
    }

    public void Dispose() => _tcp.Dispose();

    private static PacketRegistry CreateRegistry()
    {
        var registry = new PacketRegistry();
        registry.Init();
        return registry;
    }
}
