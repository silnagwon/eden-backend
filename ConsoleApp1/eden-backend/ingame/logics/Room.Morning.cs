using EdenBackend.Card;
using EdenBackend.Card.Interfaces;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Core.Dto.Response;
using EdenBackend.InGame.Utils;
using EdenBackend.Players;

namespace EdenBackend.InGame;

/// <summary>
/// 아침 카드 사용과 방어. 모두 방 액터에서 실행된다.
///
///   사용 : 자기 턴에 한 요청으로 1장 이상 쓴다. 공격은 1장까지. 방어 카드는 공격받을 때만 쓸 수 있다.
///          요청 전체를 먼저 검사하고, 하나라도 잘못됐으면 아무것도 적용하지 않는다. (턴 유지, 다시 보낼 수 있음)
///   공격 : 대상의 반응을 기다렸다가 적용한다. 기다리는 동안 턴 시간은 멈추고, 턴도 넘어가지 않는다.
///          방어 카드를 내면 막히고, 방어하지 않거나 시간이 지나면 피해를 받는다.
///   종료 : 손패가 상한을 넘으면 버리기를 요구하고, 아니면 턴을 넘긴다. (logics/Room.Hand.cs)
///
/// 아침의 카드 사용은 공개라서 누가 무엇을 누구에게 썼는지 전원에게 알린다.
/// </summary>
public sealed partial class Room
{
    private const int GuardReactionSeconds = 3; // 방어 반응 대기 시간 [초안]

    /// <summary>대상의 반응을 기다리는 공격. 공격은 턴마다 1장이고 끝나야 턴이 넘어가므로 동시에 하나뿐이다.</summary>
    private sealed record PendingAttack(
        InGamePlayer Attacker, InGamePlayer Target, BaseCard Card, InGameTickManager.Handle Timer, int TurnSecondsLeft);

    private readonly record struct MorningCardUse(BaseCard Card, InGamePlayer? Target);

    private PendingAttack? _pendingAttack;

    private void OnUseCardMorning(Player player, UseCardMorningRequest req)
    {
        if (CurrentTurnPlayerId != player.Id || _pendingAttack != null || _awaitingDiscard)
            return; // 자기 턴이 아니거나, 이미 카드를 써서 공격 결과 / 버리기를 기다리는 중
        if (!_gamePlayers.TryGetValue(player.Id, out var gp) || !gp.IsStanding)
            return;
        if (!TryReadMorningUses(gp, req.cardDatas, out var uses))
            return; // 잘못된 요청. 카드도 턴도 그대로 둔다

        var handChanged = new HashSet<InGamePlayer> { gp };
        var notifications = new List<MorningCardUsedNotification>();
        var stolenFrom = new List<InGamePlayer>();
        MorningCardUse? attack = null;

        foreach (var use in uses)
            gp.Cards.Remove(use.Card);

        foreach (var use in uses)
        {
            switch (use.Card)
            {
                case ILootEffect loot:
                    if (!loot.CheckEffect(gp, use.Target!, _cardManager))
                        break; // 빼앗을 카드가 없음. 손패 수는 비공개라 거절하지 않고 사용한 것으로 친다
                    loot.ApplyEffect(gp, use.Target!, _cardManager);
                    handChanged.Add(use.Target!);
                    stolenFrom.Add(use.Target!);
                    break;

                case IDistributionEffect distribution:
                    if (distribution.CheckEffect(gp, _cardManager))
                        distribution.ApplyEffect(gp, _cardManager);
                    break;

                case IPhaseStatApplier when use.Card.CardType == CardType.Attack:
                    attack = use; // 나머지 카드를 모두 처리한 뒤 대상의 반응을 기다린다
                    break;

                case IPhaseStatApplier heal:
                    heal.ApplyStat(gp, use.Target!, GamePhase.Morning);
                    break;
            }

            notifications.Add(new MorningCardUsedNotification
            {
                playerId = gp.Id,
                cardId = use.Card.CardId,
                targetPlayerId = use.Target?.Id ?? 0,
                targetHp = (uint)(use.Target?.Hp ?? 0),
            });
        }

        foreach (var changed in handChanged)
            SendHand(changed);
        foreach (var notification in notifications)
            Broadcast(notification);

        // 퀘스트 달성 알림이 카드 사용 알림보다 먼저 가지 않도록 뒤에 발생시킨다. 공격은 막혀도 1회로 센다.
        foreach (var use in uses)
            RaiseCardUsed(gp, use.Card, use.Target);
        foreach (var target in stolenFrom)
            gp.RaiseSteal(target);

        if (attack is { } a)
            WaitForGuard(gp, a.Target!, a.Card);
        else
            EndTurnAfterCards();
    }

    /// <summary>
    /// 요청을 검사해 사용할 카드 목록으로 바꾼다. 하나라도 잘못됐으면 false.
    /// 빈 요청, 가지고 있지 않은 카드, 같은 카드 중복, 공격 2장 이상, 방어 카드, 잘못된 대상을 거른다.
    /// </summary>
    private bool TryReadMorningUses(InGamePlayer user, CardData[] datas, out List<MorningCardUse> uses)
    {
        uses = new List<MorningCardUse>(datas.Length);
        foreach (CardData? data in datas)
        {
            if (data == null || user.Cards.Find(c => c.InstanceId == data.cardInstanceId) is not { } card)
                return false;
            if (card.CardType == CardType.Defense || uses.Exists(u => u.Card == card))
                return false;
            if (card.CardType == CardType.Attack && uses.Exists(u => u.Card.CardType == CardType.Attack))
                return false;
            if (!TryGetMorningTarget(user, card, data.targetPlayerId, out var target))
                return false;

            uses.Add(new MorningCardUse(card, target));
        }

        return uses.Count > 0;
    }

    /// <summary>
    /// 공격 / 약탈은 서 있는 다른 플레이어, 회복은 서 있는 플레이어(자신 포함)가 대상이다.
    /// 보급은 대상이 없으며(0), 다른 값이 들어 있어도 무시한다. (target = null)
    /// </summary>
    private bool TryGetMorningTarget(InGamePlayer user, BaseCard card, uint targetId, out InGamePlayer? target)
    {
        target = null;
        if (card.CardType == CardType.Distribution)
            return true;

        if (!_gamePlayers.TryGetValue(targetId, out target) || !target.IsStanding)
            return false;

        return card.CardType == CardType.Heal || target != user;
    }

    /// <summary>대상에게 방어할지 묻고 기다린다. 그동안 턴 시간은 멈춘다.</summary>
    private void WaitForGuard(InGamePlayer attacker, InGamePlayer target, BaseCard card)
    {
        int turnSecondsLeft = SecondsLeft(_phaseTimer); // logics/Room.Sync.cs
        CancelPhaseTimer();

        var timer = _tickManager.Invoke(GuardReactionSeconds, () => ResolvePendingAttack(blocked: false));
        _pendingAttack = new PendingAttack(attacker, target, card, timer, turnSecondsLeft);
        target.Send(new AttackGuardGuideNotification());
    }

    private void OnGuardAttackMorning(Player player, GuardAttackMorningRequest req)
    {
        if (_pendingAttack is not { } attack || attack.Target.Id != player.Id)
            return; // 이 플레이어를 기다리는 공격이 없음

        if (!req.useDefense)
        {
            ResolvePendingAttack(blocked: false);
            return;
        }

        var gp = attack.Target;
        if (gp.Cards.Find(c => c.InstanceId == req.cardInstanceId) is not { CardType: CardType.Defense } card)
            return; // 가지고 있지 않거나 방어 카드가 아님. 시간 안에 다시 보낼 수 있다

        gp.Cards.Remove(card);
        SendHand(gp);
        RaiseCardUsed(gp, card, null);
        ResolvePendingAttack(blocked: true);
    }

    /// <summary>기다리던 공격을 끝낸다. 막히지 않았으면 피해와 기절을 처리하고, 결과를 알린 뒤 공격자의 턴을 마친다.</summary>
    private void ResolvePendingAttack(bool blocked)
    {
        if (TakePendingAttackAndResumeTurn() is not { } attack)
            return;

        var target = attack.Target;
        int before = target.Hp;
        if (!blocked)
            ((IPhaseStatApplier)attack.Card).ApplyStat(attack.Attacker, target, GamePhase.Morning);

        int damage = before - target.Hp;
        bool fainted = before > 0 && !target.IsStanding;
        if (fainted)
            target.FaintCount++; // 다음 라운드 최대 체력이 줄어든다

        Broadcast(new MorningAttackResultNotification
        {
            attackerId = attack.Attacker.Id,
            targetPlayerId = target.Id,
            blocked = blocked,
            targetHp = (uint)target.Hp,
        });

        if (damage > 0)
            target.RaiseDamage(attack.Attacker, damage);
        if (fainted)
            RaiseFaints([target]);

        EndTurnAfterCards();
    }

    /// <summary>기다리던 공격을 꺼내고 멈춰 둔 턴 시간을 다시 돌린다. 없으면 null.</summary>
    private PendingAttack? TakePendingAttackAndResumeTurn()
    {
        if (_pendingAttack is not { } attack)
            return null;

        _pendingAttack = null;
        attack.Timer.Cancel();
        SetPhaseTimer(attack.TurnSecondsLeft, NextTurn);
        return attack;
    }

    /// <summary>공격자나 대상이 게임에서 나가면 기다리던 공격을 버린다. Eliminate 가 턴을 넘기기 전에 호출한다.</summary>
    private void DropPendingAttackOf(uint leftPlayerId)
    {
        if (_pendingAttack is not { } attack)
            return;
        if (attack.Attacker.Id != leftPlayerId && attack.Target.Id != leftPlayerId)
            return;

        TakePendingAttackAndResumeTurn();
        if (attack.Target.Id == leftPlayerId)
            EndTurnAfterCards(); // 공격자가 나갔으면 Eliminate 가 턴을 넘긴다
    }

    /// <summary>카드를 다 쓴 뒤 턴을 마친다. 손패가 초과면 버린 뒤에 넘어간다. (OnDiscardCard)</summary>
    private void EndTurnAfterCards()
    {
        if (CurrentTurnPlayerId is { } id && _gamePlayers.TryGetValue(id, out var gp) && RequireDiscardIfOverflow(gp))
            return;

        NextTurn();
    }
}
