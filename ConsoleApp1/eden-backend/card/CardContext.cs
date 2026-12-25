using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Response;
using EdenBackend.InGame;

namespace EdenBackend.Card;

/// <summary>
/// 카드 효과가 쓰는 동작 모음. 카드는 이 동작들을 조합해 효과를 만든다.
///
/// 동작은 체력과 손패를 바로 바꾸고, 무슨 일이 있었는지 기록한다. 알림과 퀘스트 이벤트는 카드가 신경 쓰지 않아도
/// Game 이 이 기록을 보고 처리한다. 함께 처리되는 카드(아침 요청 하나, 밤 한 번)는 하나의 CardContext 를 같이 쓴다.
///
/// 새 동작이 필요하면 여기에 추가한다.
/// 아침 알림에는 카드 대상의 체력만 실린다. 아침에 대상이 아닌 사람의 체력을 바꾸는 카드를 만들려면 패킷도 늘려야 한다.
/// </summary>
public sealed class CardContext
{
    private const int ProtectedHp = 1; // ProtectFromFaint 로 기절을 면했을 때 남는 체력

    private readonly GamePhase _phase;
    private readonly CardManager _cardManager;
    private readonly HashSet<InGamePlayer> _protected = new();
    private InGamePlayer? _user;
    private InGamePlayer? _target;

    // ---- 기록 (Game 이 읽는다) ----
    internal List<NightEffect> Effects { get; } = new();         // 밤 결과로 공개할 효과
    internal HashSet<InGamePlayer> HandChanged { get; } = new(); // 손패가 바뀌어 다시 보내야 하는 사람
    internal List<(InGamePlayer User, InGamePlayer Target)> Steals { get; } = new();
    internal List<(InGamePlayer User, InGamePlayer Target, int Amount)> Damages { get; } = new();
    internal HashSet<InGamePlayer> Fainted { get; } = new();

    internal CardContext(GamePhase phase, CardManager cardManager)
    {
        _phase = phase;
        _cardManager = cardManager;
    }

    /// <summary>카드 한 장의 효과를 적용한다. 공격인데 대상에게 남은 방어(밤에 낸 것)가 있으면 하나를 소모하고 카드 전체가 막힌다.</summary>
    internal void Apply(BaseCard card, InGamePlayer user, InGamePlayer? target)
    {
        if (card.CanBeBlocked && target is { GuardCount: > 0 })
        {
            target.GuardCount--;
            AddEffect(NightEffectType.AttackBlocked, target);
            return;
        }

        _user = user;
        _target = target;
        card.Apply(this);
    }

    // ---- 카드가 쓰는 정보 ----

    /// <summary>카드를 쓴 사람.</summary>
    public InGamePlayer User => _user ?? throw new InvalidOperationException("no card is being applied");

    /// <summary>카드의 대상. 대상이 없는 카드(CardTarget.None)는 쓸 수 없다.</summary>
    public InGamePlayer Target => _target ?? throw new InvalidOperationException("this card has no target");

    /// <summary>밤인지. 직업 패시브는 밤에만 적용한다.</summary>
    public bool IsNight => _phase == GamePhase.Night;

    // ---- 카드가 쓰는 동작 ----

    /// <summary>체력을 amount 만큼 깎는다. 0 이 되면 기절한다.</summary>
    public void Damage(InGamePlayer target, int amount)
    {
        int before = target.Hp;
        int lowest = _protected.Contains(target) ? ProtectedHp : 0;
        target.Hp = Math.Min(before, Math.Max(lowest, before - amount)); // 이미 기절한 사람의 체력이 늘지 않도록 before 를 넘기지 않는다

        int damage = before - target.Hp;
        AddEffect(NightEffectType.Attacked, target, damage);
        if (damage == 0)
            return;

        Damages.Add((User, target, damage));
        if (!target.IsStanding)
        {
            target.AddFaint();
            Fainted.Add(target);
        }
    }

    /// <summary>체력을 amount 만큼 늘린다. 기절한 사람은 회복하지 않는다.</summary>
    public void Heal(InGamePlayer target, int amount)
    {
        if (!target.IsStanding)
            return;

        target.Hp += amount;
        AddEffect(NightEffectType.Healed, target, amount);
    }

    /// <summary>함께 처리되는 동안 피해를 받아도 기절하지 않고 체력 1 로 버티게 한다. 이 뒤에 받는 피해부터 적용된다.</summary>
    public void ProtectFromFaint(InGamePlayer target) => _protected.Add(target);

    /// <summary>쓴 사람이 공격 1회를 막게 한다. 다음 아침까지 유효하다. 대상이 곧 낸 사람이라 밤 결과에 넣지 않는다.</summary>
    public void Guard() => User.GuardCount++;

    /// <summary>대상의 손패에서 무작위 1장을 쓴 사람이 가져온다. 대상이 기절했거나 손패가 없으면 아무 일도 없다.</summary>
    public void Steal(InGamePlayer target)
    {
        if (!target.IsStanding || target.Cards.Count == 0)
            return;

        int index = Random.Shared.Next(target.Cards.Count);
        var card = target.Cards[index];
        target.Cards.RemoveAt(index);
        User.Cards.Add(card);

        HandChanged.Add(User);
        HandChanged.Add(target);
        Steals.Add((User, target));
        AddEffect(NightEffectType.Looted, target);
    }

    /// <summary>쓴 사람이 새 카드 count 장을 받는다. 방어와 같은 이유로 밤 결과에 넣지 않는다.</summary>
    public void Draw(int count)
    {
        for (int i = 0; i < count; i++)
            User.Cards.Add(_cardManager.CreateCardByRandom());
        HandChanged.Add(User);
    }

    private void AddEffect(NightEffectType type, InGamePlayer target, int amount = 0) => Effects.Add(new NightEffect
    {
        type = type,
        targetPlayerId = target.Id,
        amount = (uint)amount,
    });
}
