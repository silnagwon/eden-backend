using EdenBackend.Core.Sockets;
using EdenBackend.InGame;
using EdenBackend.OutGame;

namespace EdenBackend.Players;

// [임시] 카드 임시 구조체
public struct Card { }

/// <summary>
/// <para>
/// 접속한 플레이어. 세션에 하나씩 붙는다. (<see cref="Session.UserData" />)
/// </para>
/// <code>
/// 플레이어가 각 이벤트 큐에 넣는 주체다.
///   target = OutGame → OutGame 이벤트 큐
///   target = InGame  → 지금 속한 방의 이벤트 큐 (방이 없으면 버림)
/// 
/// 스레드 소유권
///   Id, Session          : 불변
///   Nickname, ColorId, FaceId : OutGame 스레드 전용 (방 액터는 <see cref="MemberProfile" /> 스냅샷을 씀)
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
    private int _hp = 5;                                  // 체력의 기본값은 5로 시작
    private int _deathCount = 0;                          // 유저는 최초에 죽은 적 없을 테니 0으로 시작
    private bool _isGuarded = false;                      // 유저는 최초에 방어막이 없을 테니 false로 시작

    // 싱글 데이터
    public uint Id { get; }                               // 플레이어의 Id (default => 0)
    public Session Session { get; }                       // 플레이어의 클라이언트 연결 상태 객체

    // -- 정보 데이터
    public string? Nickname { get; internal set; }        // 플레이어의 이름 (default => null)
    public uint ColorId { get; internal set; }            // 플레이어의 색 (default => 0 = 미설정)
    public uint FaceId { get; internal set; }             // 플레이어의 Face Id (default => 0 = 미설정)
    public bool CanSteal { get; internal set; } = false;  // 플레이어가 약탈 대상인가 (default => false)
    public PlayerJob? Job { get; internal set; }          // 플레이어의 직업 (default => null)
    public readonly List<Card> Cards;                     // 플레이어의 카드 리스트 (default => []) (시작 4장, 사이클마다 2장 드로우, 최대 6장)

    // -- 데이터 API
    /// <summary> 플레이어가 속한 방 (Thread-Safe) </summary>
    public Room? Room                                     // 플레이어가 속한 방
    {
        get => Volatile.Read(ref _room);
        internal set => Volatile.Write(ref _room, value);
    }
    /// <summary> 최대 Hp를 반환하는 함수 (Thread-Safe) </summary>
    public int MaxHp                                      // 플레이어의 최대 Hp
    {
        get {
            int initial, next;
            do {
                initial = Hp;
                next = 5 - DeathCount;
            } while (Interlocked.CompareExchange(ref _hp, next, initial) != initial);
            return next;
        }
    }
    /// <summary> 캐릭터의 생명 (Thread-Safe) </summary>
    public int Hp                                         // 플레이어의 체력
    {
        get => Volatile.Read(ref _hp);
        internal set => Volatile.Write(ref _hp, value);
    }
    /// <summary> 죽은 횟수 (Thread-Safe) </summary>
    public int DeathCount                                 // 플레이어의 죽은 횟수 (다음 라운드 HP 계산에 활용)
    {
        get => Volatile.Read(ref _deathCount);
        internal set => Volatile.Write(ref _deathCount, value);
    }
    /// <summary> 캐릭터의 방어막 (Thread-Safe) </summary>
    public bool IsGuarded                                 // 플레이어에게 방어막이 있는가
    {
        get => Volatile.Read(ref _isGuarded);
        internal set => Volatile.Write(ref _isGuarded, value);
    }

    // ======================================== Constructor ========================================

    /// <summary>
    /// 내부 생성자
    /// </summary>
    /// <param name="id">플레이어 id</param>
    /// <param name="session">클라이언트 연결</param>
    /// <param name="outGame">Out Game Packet 처리 객체</param>
    /// <param name="job">플레이어 직업</param>
    /// <param name="cards">플레이어 패 카드</param>
    private Player(uint id, Session session, OutGameWorld outGame, PlayerJob? job = null, List<Card>? cards = null)
    {
        Id = id;
        Session = session;
        _outGame = outGame;
        Job = job;
        Cards = cards ?? [];
    }

    /// <summary>
    /// <see cref="Player" /> 생성자
    /// </summary>
    /// <param name="id">플레이어의 id</param>
    /// <param name="session">플레이어의 연결</param>
    /// <param name="outGame">Out Game 패킷 처리자</param>
    internal Player(uint id, Session session, OutGameWorld outGame): this(id, session, outGame, null, []) {}

    // ======================================== Helper ========================================

    /// <summary>
    /// 패킷을 보내는 함수 (Thread-Safe)
    /// </summary>
    /// <param name="packet">보낼 패킷</param>
    public bool Send(IPacket packet)
        => Session.Send(packet);

    /// <summary>
    /// 행동을 할 수 있는지 확인하는 함수 (Thread-Safe)
    /// </summary>
    public bool CanDo()
        => Hp <= 0;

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