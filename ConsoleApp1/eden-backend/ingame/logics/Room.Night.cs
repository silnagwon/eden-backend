using EdenBackend.Card;
using EdenBackend.Card.Interfaces;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Players;

namespace EdenBackend.InGame;

/// <summary>
/// 밤 카드 제출, 경찰 조사, 결과 처리. 모두 방 액터에서 실행된다.
///
///   제출   : 한 사람당 카드 1장. 제출한 카드는 바로 손패에서 빠지고 효과는 밤이 끝날 때 적용된다.
///            잘못된 제출은 무시하며 제출로 치지 않는다. (다시 낼 수 있음)
///   조사   : 경찰은 카드를 내는 대신 손패 1장을 버리고 1명을 조사할 수 있다. 둘 중 하나만 가능하다.
///            결과(마피아 여부)는 본인에게만 바로 알린다.
///   처리   : EndNight 가 ResolveNight 를 호출한다. 동시에 낸 것으로 보고 아래 순서로 적용한다.
///            방어 → 약탈 → 보급 → 회복 → 공격 → 기절
///            (같은 밤에 기절해도 낸 카드는 적용된다. 같은 종류끼리는 제출한 순서,
///             단 공격은 마피아가 먼저라 방어가 마피아의 공격부터 막는다)
///   공개   : 효과와 대상만 전원에게 알린다. 낸 사람은 알리지 않는다.
///
/// 처리 전에 게임에서 나간 사람이 낸 카드는 버린다. 대상이 나갔으면 효과 없이 사용한 것으로만 센다.
/// </summary>
public sealed partial class Room
{
    private readonly record struct NightSubmission(InGamePlayer User, BaseCard Card, InGamePlayer? Target);

    private readonly List<NightSubmission> _nightSubmissions = new(); // 이번 밤에 제출된 카드 (제출 순서)

    private void OnUseCardNight(Player player, UseCardNightRequest req)
    {
        if (_phase != Phase.Night || _nightSubmitted.Contains(player.Id))
            return; // 밤이 아니거나 이미 제출함
        if (!_gamePlayers.TryGetValue(player.Id, out var gp) || !gp.CanDo())
            return; // 기절함

        if (req.cardDatas is not [{ } data])
            return; // 밤에는 1장만. (안 내는 것은 UseNoCardNightRequest)
        if (gp.Cards.Find(c => c.InstanceId == data.cardInstanceId) is not { } card)
            return; // 가지고 있지 않은 카드
        if (!TryGetNightTarget(gp, card, data.targetPlayerId, out var target))
            return; // 잘못된 대상

        gp.Cards.Remove(card);
        _nightSubmissions.Add(new NightSubmission(gp, card, target));
        _nightSubmitted.Add(player.Id);
        SendHand(gp);
        gp.RaiseNightSubmit(1);

        EndNightIfAllSubmitted();
    }

    /// <summary>
    /// 경찰 조사. 밤 카드 제출을 대신하므로 조사한 밤에는 카드를 낼 수 없고, 카드를 냈으면 조사할 수 없다.
    /// 대상은 서 있는 다른 플레이어. 잘못된 요청은 무시하며 카드도 잃지 않는다. (다시 시도할 수 있음)
    /// </summary>
    private void OnUsePoliceActive(Player player, UsePoliceActiveRequest req)
    {
        if (_phase != Phase.Night || _nightSubmitted.Contains(player.Id))
            return; // 밤이 아니거나 이미 제출 / 조사함
        if (!_gamePlayers.TryGetValue(player.Id, out var gp) || !gp.CanDo() || gp.Job != PlayerJob.POLICE)
            return; // 기절했거나 경찰이 아님

        if (gp.Cards.Find(c => c.InstanceId == req.discardCardInstanceId) is not { } card)
            return; // 가지고 있지 않은 카드
        if (!_gamePlayers.TryGetValue(req.targetPlayerId, out var target) || target == gp || !target.CanDo())
            return; // 잘못된 대상

        gp.Cards.Remove(card); // 버리는 것이라 카드 효과도, 카드 사용 이벤트도 없다
        _nightSubmitted.Add(player.Id);
        SendHand(gp);
        gp.Send(new PoliceResultNotification
        {
            targetPlayerId = target.Id,
            isMafia = target.Job == PlayerJob.MAFIA,
        });
        gp.RaiseNightSubmit(0); // 카드를 제출한 것이 아니므로 밤 미제출 퀘스트를 깨지 않는다

        EndNightIfAllSubmitted();
    }

    /// <summary>
    /// 공격 / 약탈은 서 있는 다른 플레이어, 회복은 서 있는 플레이어(자신 포함)가 대상이다.
    /// 방어 / 보급은 대상이 없으며, 요청에 들어 있어도 무시한다. (target = null)
    /// </summary>
    private bool TryGetNightTarget(InGamePlayer user, BaseCard card, uint? targetId, out InGamePlayer? target)
    {
        target = null;
        if (card.CardType is CardType.Defense or CardType.Distribution)
            return true;

        if (targetId is not { } id || !_gamePlayers.TryGetValue(id, out target) || !target.CanDo())
            return false;

        return card.CardType == CardType.Heal || target != user;
    }

    /// <summary>제출된 카드를 한꺼번에 처리하고 결과를 공개한다. EndNight 가 호출한다.</summary>
    private void ResolveNight()
    {
        var submissions = _nightSubmissions.Where(s => IsInGame(s.User)).ToArray();
        _nightSubmissions.Clear();

        var standing = _gamePlayers.Values.Where(gp => gp.CanDo()).ToArray(); // 처리 전에 서 있던 사람
        var effects = new List<NightEffect>();
        var handChanged = new HashSet<InGamePlayer>();
        var steals = new List<NightSubmission>(); // 성공한 약탈

        foreach (var s in submissions)
            if (s.Card is IDefenseEffect defense && defense.CheckEffect(s.User))
                defense.ApplyEffect(s.User); // 결과에 넣지 않는다. 대상이 곧 낸 사람이라 정체가 드러난다

        foreach (var s in submissions)
        {
            if (s.Card is not ILootEffect loot || s.Target is not { } target || !IsInGame(target))
                continue;
            if (!loot.CheckEffect(s.User, target, _cardManager))
                continue; // 빼앗을 카드가 없음

            loot.ApplyEffect(s.User, target, _cardManager);
            handChanged.Add(s.User);
            handChanged.Add(target);
            effects.Add(MakeEffect(NightEffectType.Looted, target));
            steals.Add(s);
        }

        foreach (var s in submissions)
        {
            if (s.Card is not IDistributionEffect distribution || !distribution.CheckEffect(s.User, _cardManager))
                continue;

            distribution.ApplyEffect(s.User, _cardManager); // 방어와 같은 이유로 결과에 넣지 않는다
            handChanged.Add(s.User);
        }

        // 회복이 공격보다 먼저다. 체력 1 인 사람이 회복과 공격을 함께 받으면 버틴다.
        var savedByDoctor = new HashSet<InGamePlayer>();
        foreach (var s in submissions)
        {
            if (s.Card.CardType != CardType.Heal || s.Target is not { } target || !IsInGame(target))
                continue;

            int before = target.Hp;
            ((ITimeBaseStatApplier)s.Card).ApplyStat(s.User, target, Time.Night);
            effects.Add(MakeEffect(NightEffectType.Healed, target, target.Hp - before));
            if (s.User.Job == PlayerJob.DOCTOR)
                savedByDoctor.Add(target);
        }

        // 방어는 첫 공격만 막으므로, 마피아의 공격을 먼저 처리해 우선으로 막게 한다. (정렬은 제출 순서를 유지한다)
        foreach (var s in submissions.OrderBy(s => s.User.Job == PlayerJob.MAFIA ? 0 : 1))
        {
            if (s.Card.CardType == CardType.Attack && s.Target is { } target && IsInGame(target))
                effects.Add(ApplyNightAttack(s.User, s.Card, target, savedByDoctor.Contains(target)));
        }

        foreach (var gp in _gamePlayers.Values)
            gp.IsGuarded = false; // 쓰이지 않은 방어도 그 밤에만 유효하다

        var fainted = standing.Where(gp => !gp.CanDo()).ToArray();
        foreach (var gp in fainted)
            gp.DeathCount++; // 다음 라운드 최대 체력이 줄어든다

        foreach (var gp in handChanged)
            SendHand(gp);
        Broadcast(new NightResultNotification
        {
            round = (uint)_round,
            cycle = (uint)_cycle,
            // 처리(제출) 순서로 낸 사람을 짐작할 수 없도록 정렬한다
            effects = effects.OrderBy(e => e.type).ThenBy(e => e.targetPlayerId).ThenBy(e => e.amount).ToArray(),
            faintedPlayerIds = fainted.Select(gp => gp.Id).ToArray(),
            hps = _gamePlayers.Values.Select(gp => new PlayerHp { playerId = gp.Id, hp = (uint)gp.Hp }).ToArray(),
        });

        // 퀘스트 달성 알림이 밤 결과보다 먼저 가지 않도록 마지막에 발생시킨다.
        foreach (var s in submissions)
            RaiseCardUsed(s.User, s.Card, s.Target);
        foreach (var s in steals)
            s.User.RaiseSteal(s.Target!);
        RaiseFaints(fainted);
    }

    private static NightEffect ApplyNightAttack(InGamePlayer user, BaseCard card, InGamePlayer target, bool savedByDoctor)
    {
        bool guarded = target.IsGuarded;
        int before = target.Hp;
        ((ITimeBaseStatApplier)card).ApplyStat(user, target, Time.Night); // 방어가 있으면 소모하고 막힌다
        if (guarded)
            return MakeEffect(NightEffectType.AttackBlocked, target);

        if (savedByDoctor && !target.CanDo())
            target.Hp = 1; // 의사 패시브: 의사의 회복을 받은 밤에는 기절하지 않는다

        int damage = before - target.Hp;
        if (damage > 0)
            target.RaiseDamage(user, damage);
        return MakeEffect(NightEffectType.Attacked, target, damage);
    }

    /// <summary>제출한 뒤 게임에서 나가지 않았는지.</summary>
    private bool IsInGame(InGamePlayer gp) => _gamePlayers.ContainsKey(gp.Id);

    private static NightEffect MakeEffect(NightEffectType type, InGamePlayer target, int amount = 0) => new()
    {
        type = type,
        targetPlayerId = target.Id,
        amount = (uint)amount,
    };
}
