using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Response;
using EdenBackend.InGame.Utils;

namespace EdenBackend.InGame;

/// <summary>
/// 상태 재동기화. 방 액터에서 실행된다.
///
/// 알림에 상태 버전이 실리지 않아 클라가 어디까지 받았는지 알 수 없으므로, 요청의 lastStateVersion 은 쓰지 않고
/// 항상 현재 상태 전체를 보낸다. 이미 지나간 일(밤 결과, 경찰 조사 결과, 채팅)은 다시 보내지 않는다.
///
/// 복귀 티켓으로 기존 플레이어의 연결을 교체한 경우에도 본인에게만 현재 상태를 전송한다.
/// </summary>
internal sealed partial class Game
{
    /// <summary>viewerId 에게 보여 줄 현재 게임 상태 전체. 비공개 정보는 본인 것만 담는다.</summary>
    internal GameState MakeState(uint viewerId) => new()
    {
        round = (uint)_round,
        cycle = (uint)_cycle,
        phase = _phase,
        secondsLeft = (uint)(_pendingAttack?.TurnSecondsLeft ?? SecondsLeft(_phaseTimer)),
        turnPlayerId = CurrentTurnPlayerId ?? 0,
        turnOrder = _phase == GamePhase.Morning ? _turnOrder.Where(CanTakeTurn).ToArray() : [],
        pendingAttack = _pendingAttack is { } attack
            ? new PendingAttackState
            {
                attackerId = attack.Attacker.Id,
                targetPlayerId = attack.Target.Id,
                secondsLeft = (uint)SecondsLeft(attack.Timer),
            }
            : null,
        hps = MakeHps(),
        scores = MakeScores(),
        me = _gamePlayers.TryGetValue(viewerId, out var gp) ? MakeMyState(gp) : null,
    };

    /// <summary>비공개 정보라 본인에게만 보낸다.</summary>
    private MyState MakeMyState(InGamePlayer gp)
    {
        var quest = gp.Quests.FirstOrDefault(); // 라운드마다 1개
        return new MyState
        {
            job = gp.Job!.Value,
            mafiaPlayerIds = VisibleMafiaIds(gp),
            cards = MakeHand(gp),
            discardCount = _awaitingDiscard && CurrentTurnPlayerId == gp.Id ? (uint)HandOverflow(gp) : 0,
            nightSubmitted = _phase == GamePhase.Night && _nightActedPlayerIds.Contains(gp.Id),
            questType = quest?.Type ?? QuestType.None,
            questTargetPlayerId = quest?.TargetPlayerId ?? 0,
            questCompleted = quest?.IsCompleted ?? false,
            questBonusScore = quest?.IsCompleted == true ? (uint)quest.BonusScore : 0,
        };
    }

    private int SecondsLeft(InGameTickManager.Handle? timer) =>
        timer == null ? 0 : (int)(timer.DueTick - _tickManager.CurrentTick);
}
