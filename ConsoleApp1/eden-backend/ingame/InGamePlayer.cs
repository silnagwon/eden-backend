using System.Collections.Concurrent;
using EdenBackend.Card;
using EdenBackend.Core.Sockets;
using EdenBackend.InGame.Quests;
using EdenBackend.InGame.Utils;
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

    // -- 게임 데이터
    public int Hp { get; internal set; } = 5;             // 체력의 기본값은 5로 시작
    public int DeathCount { get; internal set; } = 0;     // 죽은 횟수 (다음 라운드 HP 계산에 활용)
    public int GuardCount { get; internal set; } = 0; // 방어막이 있는가 (최초에는 없음)
    public bool CanSteal { get; internal set; } = false;  // 약탈 대상인가 (default => false)
    public PlayerJob? Job { get; internal set; }          // 직업 (default => null)
    public readonly List<BaseCard> Cards;                     // 카드 리스트 (default => []) (시작 4장, 사이클마다 2장 드로우, 최대 6장)
    public int Score { get; internal set; } = 0;          // 누적 점수 (메인퀘 / 서브퀘, 라운드 종료 시 적용)
    public IQuest[] Quests { get; private set; } = [];    // 이번 라운드에 진행 중인 퀘스트

    public readonly ConcurrentQueue<InGameTickManager.Handle> AttackRemainingQueue = new();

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
    /// 행동을 할 수 있는지 확인하는 함수
    /// </summary>
    public bool CanDo()
        => Hp > 0;

    // ======================================== Quest ========================================

    /// <summary>
    /// 퀘스트를 추가하고 시작시킨다. 퀘스트는 Initiate 에서 필요한 이벤트를 구독한다.
    /// </summary>
    /// <param name="quest">추가할 퀘스트</param>
    /// <param name="context">퀘스트가 쓸 방 정보 (다른 플레이어, 난수, 완료 통보)</param>
    internal void QuestInsert(IQuest quest, IQuestContext context)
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

    internal void RaiseCard(uint cardId) => OnCard?.Invoke(new CardEventArgs(cardId));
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
