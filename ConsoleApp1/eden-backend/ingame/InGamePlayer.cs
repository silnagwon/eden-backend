using EdenBackend.Core.Sockets;
using EdenBackend.Players;

namespace EdenBackend.InGame;

// [임시] 카드 임시 구조체
public struct Card { }

/// <summary>
/// <para>
/// 게임 중인 플레이어. 게임 시작 시 방이 멤버마다 하나씩 만들고, 게임이 끝나면 버린다.
/// 접속 정보(Id, Session, 닉네임 등)는 <see cref="Players.Player" /> 에 있고, 여기는 게임 상태만 가진다.
/// </para>
/// <code>
/// 스레드 소유권
///   전부 방 액터 전용. 방 밖(OutGame, SocketManager)에서는 이 객체에 접근할 수 없으므로 lock / Volatile 이 필요 없다.
/// </code>
/// </summary>
public sealed class InGamePlayer
{
    // ======================================== Data ========================================
    // -- 외부 데이터
    public Player Player { get; }                         // 접속 플레이어 (Id, 패킷 전송)
    public uint Id => Player.Id;                          // 플레이어의 Id

    // -- 게임 데이터
    public int Hp { get; internal set; } = 5;             // 체력의 기본값은 5로 시작
    public int DeathCount { get; internal set; } = 0;     // 죽은 횟수 (다음 라운드 HP 계산에 활용)
    public bool IsGuarded { get; internal set; } = false; // 방어막이 있는가 (최초에는 없음)
    public bool CanSteal { get; internal set; } = false;  // 약탈 대상인가 (default => false)
    public PlayerJob? Job { get; internal set; }          // 직업 (default => null)
    public readonly List<Card> Cards;                     // 카드 리스트 (default => []) (시작 4장, 사이클마다 2장 드로우, 최대 6장)

    // -- 데이터 API
    /// <summary> 최대 Hp를 반환하는 함수 (호출 시 Hp 를 최대 Hp 로 맞춘다) </summary>
    public int MaxHp
    {
        get
        {
            Hp = 5 - DeathCount;
            return Hp;
        }
    }

    // ======================================== Constructor ========================================

    /// <summary>
    /// <see cref="InGamePlayer" /> 생성자
    /// </summary>
    /// <param name="player">접속 플레이어</param>
    /// <param name="job">플레이어 직업</param>
    /// <param name="cards">플레이어 패 카드</param>
    internal InGamePlayer(Player player, PlayerJob? job = null, List<Card>? cards = null)
    {
        Player = player;
        Job = job;
        Cards = cards ?? [];
    }

    // ======================================== Helper ========================================

    /// <summary>
    /// 패킷을 보내는 함수
    /// </summary>
    /// <param name="packet">보낼 패킷</param>
    public bool Send(IPacket packet)
        => Player.Send(packet);

    /// <summary>
    /// 행동을 할 수 있는지 확인하는 함수
    /// </summary>
    public bool CanDo()
        => Hp <= 0;

    /// <summary>
    /// String 캐스팅 오버라이드
    /// </summary>
    /// <returns>객체의 텍스트 변환 결과</returns>
    public override string ToString()
        => $"InGamePlayer({Id}, {Job?.ToString() ?? "-"}, Hp {Hp})";
}
