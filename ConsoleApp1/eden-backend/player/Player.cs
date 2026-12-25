using EdenBackend.Core.Sockets;
using EdenBackend.InGame;
using EdenBackend.OutGame;

namespace EdenBackend.Players;

/// <summary>
/// <para>
/// 접속한 플레이어. 세션에 하나씩 붙는다. (<see cref="Session.UserData" />)
/// 접속 단위 정보만 가진다. 게임 상태(직업, 체력, 카드 등)는 <see cref="InGamePlayer" /> 에 있다.
/// </para>
/// <code>
/// 플레이어가 각 이벤트 큐에 넣는 주체다.
///   target = OutGame → OutGame 이벤트 큐
///   target = InGame  → 지금 속한 방의 이벤트 큐 (방이 없으면 버림)
/// 
/// 스레드 소유권
///   Id는 불변. Session은 복귀 시에만 SocketManager가 교체한다.
///   Nickname, ColorId, FaceId, HatId : OutGame 스레드 전용 (방 액터는 <see cref="MemberProfile" /> 스냅샷을 씀)
///   JoinId               : OutGame 스레드 전용 (방 액터는 참가할 때 받은 값을 들고 있다가 그대로 돌려준다)
///   Room                 : OutGame 스레드만 쓰고, <see cref="SocketManager" /> 스레드는 라우팅용으로 읽기만 한다
/// </code>
/// </summary>
public sealed class Player
{
    // ======================================== Data ========================================
    // -- 외부 데이터
    private readonly OutGameWorld _outGame;               // Out Game Packet 관리 객체

    // -- 내부 실제 데이터
    private Room? _room;                                  // default => null

    // 싱글 데이터
    public uint Id { get; }                               // 플레이어의 Id (default => 0)
    private Session _session;
    public Session Session => Volatile.Read(ref _session);
    internal void Rebind(Session session) => Volatile.Write(ref _session, session);
    internal bool ReceivedPacket { get; set; }
    internal string? ResumeKey { get; set; }
    internal long? ResumeDeadline { get; set; }

    // -- 정보 데이터
    public string? Nickname { get; internal set; }        // 플레이어의 이름 (default => null)
    public uint ColorId { get; internal set; }            // 플레이어의 목도리 색 (default => 0 = 미설정)
    public uint FaceId { get; internal set; }             // 플레이어의 Face Id (default => 0 = 미설정)
    public uint HatId { get; internal set; }              // 플레이어의 모자 (default => 0 = 없음)

    /// <summary>
    /// 방 생성/참가마다 1씩 늘어나는 번호. 지금 <see cref="Room" /> 이 몇 번째 참가의 결과인지 나타낸다.
    /// 같은 방에 다시 들어간 경우, 이전 참가에 대한 늦은 해제 이벤트를 방 비교만으로는 구분할 수 없어서 쓴다.
    /// </summary>
    internal uint JoinId { get; set; }

    // -- 데이터 API
    /// <summary> 플레이어가 속한 방 (Thread-Safe) </summary>
    public Room? Room                                     // 플레이어가 속한 방
    {
        get => Volatile.Read(ref _room);
        internal set => Volatile.Write(ref _room, value);
    }

    // ======================================== Constructor ========================================

    /// <summary>
    /// <see cref="Player" /> 생성자
    /// </summary>
    /// <param name="id">플레이어의 id</param>
    /// <param name="session">플레이어의 연결</param>
    /// <param name="outGame">Out Game 패킷 처리자</param>
    internal Player(uint id, Session session, OutGameWorld outGame)
    {
        Id = id;
        _session = session;
        _outGame = outGame;
    }

    // ======================================== Helper ========================================

    /// <summary>
    /// 패킷을 보내는 함수 (Thread-Safe)
    /// </summary>
    /// <param name="packet">보낼 패킷</param>
    public bool Send(IPacket packet)
        => Session.Send(packet);

    /// <summary>
    /// String 캐스팅 오버라이드 (Thread-Safe)
    /// </summary>
    /// <returns>객체의 텍스트 변환 결과</returns>
    public override string ToString()
        => $"Player({Id}, {Nickname ?? "-"})";

    // ======================================== Method ========================================

    /// <summary>
    /// <para>
    /// 수신 패킷을 <see cref="target"/>에 맞는 이벤트 큐로 넘긴다. <see cref="SocketManager"/> 스레드에서 호출된다.
    /// </para>
    /// <para>
    /// (readonly packet => Thread-Safe)
    /// </para>
    /// </summary>
    /// <param name="target">패킷을 보낼 상대</param>
    /// <param name="packet">보낼 패킷</param>
    internal void OnPacket(PacketTarget target, IPacket packet)
    {
        switch (target)
        {
            case PacketTarget.OutGame:
                _outGame.Post(new OutGameEvent.PlayerPacket(this, packet));
                break;

            case PacketTarget.InGame:
                // 방 액터도 보낸 사람이 참가자인지 다시 확인하므로, 여기서 경합이 있어도 안전하다.
                Room?.Post(new RoomEvent.PlayerPacket(this, packet)); // 방이 있을 때만 패킷 전송
                break;
        }
    }
}