using EdenBackend.Card;
using EdenBackend.Core.Sockets;
using EdenBackend.InGame.Quests;
using EdenBackend.Players;

namespace EdenBackend.InGame;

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

    // -- 체력 규칙
    private const int BaseMaxHp = 5;                      // 기절한 적이 없을 때의 최대 체력
    private const int MinMaxHp = 1;                       // 최대 체력의 하한. 0 이면 기절한 채로 라운드를 시작하게 된다

    // -- 게임 데이터
    public int Hp { get; internal set; } = BaseMaxHp;     // 현재 체력. 0 이면 기절
    public int FaintCount { get; private set; } = 0;      // 기절 횟수 (다음 라운드 HP 계산에 활용)
    public int GuardCount { get; internal set; } = 0;     // 막을 수 있는 공격 횟수 (밤 방어용. 매 아침 0 으로 되돌림)
    public bool CanSteal { get; internal set; } = false;  // 약탈 대상인가 (default => false)
    public PlayerJob? Job { get; internal set; }          // 직업 (default => null)
    public readonly List<BaseCard> Cards;                     // 카드 리스트 (default => []) (시작 4장, 사이클마다 2장 드로우, 최대 6장)
    public int Score { get; internal set; } = 0;          // 누적 점수 (메인퀘 / 서브퀘, 라운드 종료 시 적용)
    public IQuest[] Quests { get; private set; } = [];    // 이번 라운드에 진행 중인 퀘스트

    // -- 이벤트 (퀘스트 등이 구독한다. 발생은 방 액터가 Raise* 로 한다)
    public event Action<CardEventArgs>? OnCard;
    public event Action<AttackEventArgs>? OnAttack;
    public event Action<HealEventArgs>? OnHeal;
    public event Action<StealEventArgs>? OnSteal;
    public event Action<DamageEventArgs>? OnDamage;
    public event Action<FaintEventArgs>? OnFaint;
    public event Action<NightSubmitEventArgs>? OnNightSubmit;
    public event Action<ChattingEventArgs>? OnChatting;
    public event Action? OnRoundEnd;                      // 라운드 종료 직전 (끝나야 판정되는 퀘스트용)

    // -- 데이터 API
    /// <summary> 최대 Hp. 5 - 기절 횟수, 최소 1. 읽기만 하며 Hp 는 바꾸지 않는다 (되돌리려면 <see cref="ResetHpToMax" />) </summary>
    public int MaxHp
        => Math.Max(MinMaxHp, BaseMaxHp - FaintCount);

    /// <summary> Hp 를 최대 Hp 로 되돌린다. 라운드 시작 시 방 액터가 호출한다 </summary>
    internal void ResetHpToMax()
        => Hp = MaxHp;

    // ======================================== Constructor ========================================

    /// <summary>
    /// <see cref="InGamePlayer" /> 생성자
    /// </summary>
    /// <param name="player">접속 플레이어</param>
    /// <param name="job">플레이어 직업</param>
    /// <param name="cards">플레이어 패 카드</param>
    internal InGamePlayer(Player player, PlayerJob? job = null, List<BaseCard>? cards = null)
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
    /// 서 있는지. (기절하지 않음) 기절하면 턴, 카드 사용, 밤 제출을 할 수 없다
    /// </summary>
    public bool IsStanding
        => Hp > 0;

    /// <summary>
    /// 손패에서 카드 한 장을 찾는 함수. 가지고 있지 않으면 null
    /// </summary>
    /// <param name="cardInstanceId">찾을 카드의 InstanceId</param>
    public BaseCard? FindCard(uint? cardInstanceId)
        => Cards.Find(c => c.InstanceId == cardInstanceId);

    /// <summary>
    /// 기절 횟수를 1 늘린다. 다음 라운드 최대 체력이 줄어든다. 기절 판정을 한 방 액터가 기절마다 한 번 호출한다
    /// </summary>
    internal void AddFaint()
        => FaintCount++;

    // ======================================== Quest ========================================

    /// <summary>
    /// 퀘스트를 추가하고 시작시킨다. 퀘스트는 Initiate 에서 필요한 이벤트를 구독한다.
    /// </summary>
    /// <param name="quest">추가할 퀘스트</param>
    /// <param name="context">퀘스트가 쓸 방 정보 (다른 플레이어, 난수, 완료 통보)</param>
    internal void AddQuest(IQuest quest, IQuestContext context)
    {
        Quests = [.. Quests, quest];
        quest.Initiate(this, context);
    }

    /// <summary>
    /// 진행 중인 퀘스트를 모두 해제한다. (구독 해제) 라운드 종료 / 게임 종료 / 퇴장 시 호출한다.
    /// </summary>
    internal void ClearQuests()
    {
        foreach (var quest in Quests)
            quest.Release();
        Quests = [];
    }

    // ======================================== Event Raise ========================================
    // 방 액터에서만 호출한다.

    internal void RaiseCard(uint cardInstanceId) => OnCard?.Invoke(new CardEventArgs(cardInstanceId));
    internal void RaiseAttack(InGamePlayer target) => OnAttack?.Invoke(new AttackEventArgs(target));
    internal void RaiseHeal(InGamePlayer target) => OnHeal?.Invoke(new HealEventArgs(target));
    internal void RaiseSteal(InGamePlayer target) => OnSteal?.Invoke(new StealEventArgs(target));
    internal void RaiseDamage(InGamePlayer? attacker, int amount) => OnDamage?.Invoke(new DamageEventArgs(attacker, amount));
    internal void RaiseFaint(bool isFirstInRound) => OnFaint?.Invoke(new FaintEventArgs(isFirstInRound));
    internal void RaiseNightSubmit(int cardCount) => OnNightSubmit?.Invoke(new NightSubmitEventArgs(cardCount));
    internal void RaiseChatting(string message) => OnChatting?.Invoke(new ChattingEventArgs(message));
    internal void RaiseRoundEnd() => OnRoundEnd?.Invoke();

    /// <summary>
    /// String 캐스팅 오버라이드
    /// </summary>
    /// <returns>객체의 텍스트 변환 결과</returns>
    public override string ToString()
        => $"InGamePlayer({Id}, {Job?.ToString() ?? "-"}, Hp {Hp})";
}
