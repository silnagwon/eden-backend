using EdenBackend.Core.Sockets;
using EdenBackend.InGame;
using EdenBackend.OutGame;

namespace EdenBackend.Players;

/// <summary>
/// 접속한 플레이어. 세션에 하나씩 붙는다. (Session.UserData)
///
/// 플레이어가 각 이벤트 큐에 넣는 주체다.
///   target = OutGame → OutGame 이벤트 큐
///   target = InGame  → 지금 속한 방의 이벤트 큐 (방이 없으면 버림)
///
/// 스레드 소유권
///   Id, Session          : 불변
///   Nickname, ColorId, FaceId : OutGame 스레드 전용 (방 액터는 MemberProfile 스냅샷을 씀)
///   Room                 : OutGame 스레드만 쓰고, SocketManager 스레드는 라우팅용으로 읽기만 한다
/// </summary>
public sealed class Player
{
    private readonly OutGameWorld _outGame;
    private Room? _room;

    public uint Id { get; }
    public Session Session { get; }

    public string? Nickname { get; internal set; }
    public uint ColorId { get; internal set; } // 0 이면 미설정
    public uint FaceId { get; internal set; }  // 0 이면 미설정

    public Room? Room
    {
        get => Volatile.Read(ref _room);
        internal set => Volatile.Write(ref _room, value);
    }

    internal Player(uint id, Session session, OutGameWorld outGame)
    {
        Id = id;
        Session = session;
        _outGame = outGame;
    }

    /// <summary>어느 스레드에서 호출해도 된다.</summary>
    public bool Send(IPacket packet) => Session.Send(packet);

    /// <summary>
    /// 수신 패킷을 target 에 맞는 이벤트 큐로 넘긴다. SocketManager 스레드에서 호출된다.
    /// </summary>
    internal void OnPacket(PacketTarget target, IPacket packet)
    {
        switch (target)
        {
            case PacketTarget.OutGame:
                _outGame.Post(new OutGameEvent.PlayerPacket(this, packet));
                break;

            case PacketTarget.InGame:
                // 방에 들어가기 전이거나 방을 나간 직후라면 버린다.
                // 방 액터도 보낸 사람이 참가자인지 다시 확인하므로, 여기서 경합이 있어도 안전하다.
                Room?.Post(new RoomEvent.PlayerPacket(this, packet));
                break;
        }
    }

    public override string ToString() => $"Player({Id}, {Nickname ?? "-"})";
}
