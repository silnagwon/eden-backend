using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Response;
using EdenBackend.InGame.Utils;
using EdenBackend.Players;

namespace EdenBackend.InGame;

/// <summary>
/// 상태 재동기화. 방 액터에서 실행된다.
///
/// 알림에 상태 버전이 실리지 않아 클라가 어디까지 받았는지 알 수 없으므로, 요청의 lastStateVersion 은 쓰지 않고
/// 항상 현재 상태 전체를 보낸다. 이미 지나간 일(밤 결과, 경찰 조사 결과, 채팅)은 다시 보내지 않는다.
///
/// 연결이 끊기면 방에서 나가며 탈락하므로, 연결은 유지된 채 클라가 상태를 잃었을 때(화면 재진입 등)만 쓸 수 있다.
/// </summary>
public sealed partial class Room
{
    /// <summary>대기 중에도 답한다. 클라가 게임 종료를 놓쳤으면 game = null 로 알 수 있다.</summary>
    private void OnSynchronizeState(Player player)
    {
        player.Send(ToStateNotification());
        player.Send(new SynchronizeStateResponse
        {
            result = Result.Ok,
            game = _isPlaying ? MakeGameState(player.Id) : null,
        });
    }

    private GameState MakeGameState(uint viewerId) => new()
    {
        round = (uint)_round,
        cycle = (uint)_cycle,
        phase = _phase switch
        {
            Phase.Morning => GamePhase.Morning,
            Phase.Night => GamePhase.Night,
            _ => GamePhase.None,
        },
        secondsLeft = (uint)(_pendingAttack?.TurnSecondsLeft ?? SecondsLeft(_phaseTimer)),
        turnPlayerId = CurrentTurnPlayerId ?? 0,
        turnOrder = _phase == Phase.Morning ? _turnOrder.Where(CanTakeTurn).ToArray() : [],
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
            nightSubmitted = _phase == Phase.Night && _nightSubmitted.Contains(gp.Id),
            questType = quest?.Type ?? QuestType.None,
            questTargetPlayerId = quest?.TargetPlayerId ?? 0,
            questCompleted = quest?.IsCompleted ?? false,
        };
    }

    private int SecondsLeft(InGameTickManager.Handle? timer) =>
        timer == null ? 0 : (int)(timer.DueTick - _tickManager.CurrentTick);
}
