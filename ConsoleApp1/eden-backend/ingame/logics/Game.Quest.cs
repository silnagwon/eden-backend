using EdenBackend.Card;
using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.InGame.Quests;

namespace EdenBackend.InGame;

/// <summary>
/// 라운드와 퀘스트. 모두 방 액터에서 실행된다.
///
///   라운드 시작 : 직업 배정 후, 플레이어마다 서브 퀘스트 1개 랜덤 배정 (본인에게만 공개)
///   진행 중     : 퀘스트가 InGamePlayer 이벤트를 구독해 스스로 판정한다.
///                 달성하면 OnQuestCompleted → 달성 기록, 본인에게 즉시 알림
///   라운드 종료 : OnRoundEnd 발생(끝나야 판정되는 퀘스트) → 점수 적용 → 달성 내역 전체 공개 → 퀘스트 해제
/// </summary>
internal sealed partial class Game
{
    // ---- 라운드 상태 (방 액터 전용) ----
    /// <summary>
    /// 이번 라운드에 달성한 퀘스트. 라운드 종료 판정 중에도 빠지지 않도록
    /// 이벤트 큐를 거치지 않고 방 액터 안에서 바로 기록한다. (IQuestContext.Complete)
    /// </summary>
    private sealed record CompletedQuest(QuestType Type, int BonusScore, InGamePlayer Player);

    private readonly List<CompletedQuest> _roundCompleted = new();
    private bool _roundHadFaint;
    private readonly QuestContext _questContext;

    /// <summary>퀘스트에 넘기는 게임 정보. 방 액터 전용이라 Complete 를 바로 처리한다.</summary>
    private sealed class QuestContext(Game game) : IQuestContext
    {
        public IReadOnlyCollection<InGamePlayer> Players => game._gamePlayers.Values;
        public Random Random => System.Random.Shared;

        public void Complete(IQuest quest)
        {
            if (quest.Owner is { } owner)
                game.OnQuestCompleted(new CompletedQuest(quest.Type, quest.BonusScore, owner));
        }
    }

    /// <summary>라운드 시작 시 (직업 배정 후) StartRound 가 호출한다.</summary>
    private void AssignRoundQuests()
    {
        _roundCompleted.Clear();
        _roundHadFaint = false;

        // 직업은 StartRound 의 AssignRoundJobs 에서 먼저 배정된다. (진영에 맞는 퀘스트만 배정되도록)
        // 전원 InGamePlayer 가 준비된 뒤 배정한다. (TargetFaint 가 다른 플레이어 중에서 대상을 고름)
        foreach (var gp in _gamePlayers.Values)
        {
            gp.ClearQuests();
            if (QuestPool.DrawSubQuest(gp, _questContext.Random) is not { } quest)
                continue;

            gp.AddQuest(quest, _questContext);
            gp.Send(new QuestAssignedNotification
            {
                questType = quest.Type,
                targetPlayerId = quest.TargetPlayerId,
            });
        }
    }

    /// <summary>
    /// 라운드 정산. SettleRound 가 3사이클이 끝난 뒤 호출한다.
    /// 메인퀘 승패 판정 → 서브퀘 점수 → 팀 보너스 순으로 적용하고 결과를 공개한 뒤,
    /// 우승자 Id 를 반환한다. (없으면 빈 배열 → 다음 라운드)
    /// </summary>
    private uint[] SettleRoundScores()
    {
        // 우승 동점 판정용. 이번 정산으로 점수가 바뀌기 전에 저장한다.
        var scoreBeforeSettle = _gamePlayers.Values.ToDictionary(gp => gp.Id, gp => gp.Score);

        // 라운드가 끝나야 판정되는 퀘스트 (밤 미제출, 기절 안 함). 여기서 달성하면 _roundCompleted 에 바로 들어온다.
        foreach (var gp in _gamePlayers.Values.ToArray())
            gp.RaiseRoundEnd();

        // 메인퀘 승패는 라운드 종료 시점의 체력으로 정한다. (점수 적용 순서와 무관)
        var winnerTeam = RoundJudge.Judge(_gamePlayers.Values);

        // 정산 순서: 서브퀘 → 팀 보너스 (기절 점수는 2026-12-21 제외)
        // 서브퀘 점수 적용. 달성 후 퇴장한 플레이어 것은 제외한다.
        var results = new List<QuestResult>(_roundCompleted.Count);
        foreach (var done in _roundCompleted)
        {
            if (!_gamePlayers.ContainsKey(done.Player.Id))
                continue;

            done.Player.Score += done.BonusScore;
            results.Add(new QuestResult
            {
                playerId = done.Player.Id,
                questType = done.Type,
                bonusScore = (uint)done.BonusScore,
            });
        }

        // 팀 보너스: 승리 팀 전원 (기절한 팀원 포함)
        foreach (var gp in _gamePlayers.Values)
        {
            if (RoundJudge.TeamOf(gp) == winnerTeam)
                gp.Score += RoundJudge.TeamWinBonus;
        }

        Broadcast(new RoundResultNotification
        {
            winnerTeam = winnerTeam,
            quests = results.ToArray(),
            scores = MakeScores(), // Game.cs
        });

        foreach (var gp in _gamePlayers.Values)
            gp.ClearQuests();
        _roundCompleted.Clear();

        return GameWinnerJudge.FindWinners(_gamePlayers.Values
            .Select(gp => (gp.Id, gp.Score, scoreBeforeSettle[gp.Id])));
    }

    private void OnQuestCompleted(CompletedQuest e)
    {
        if (!_gamePlayers.ContainsKey(e.Player.Id))
            return;

        _roundCompleted.Add(e);
        e.Player.Send(new QuestCompletedNotification
        {
            questType = e.Type,
            bonusScore = (uint)e.BonusScore,
        });
    }

    // ------------------------------------------------------------------
    // 퀘스트 이벤트 발생 지점. 카드 / 피해 / 기절 처리 코드가 결과를 적용한 뒤 호출한다.
    //
    //   카드 1장 사용      → RaiseCardUsed(사용자, 카드, 대상)   (아침 사용, 밤 결과 처리 공통)
    //   카드로 생긴 일     → RaiseCardResults(context)         (약탈 성공, 피해, 기절. CardContext 가 기록한 것)
    // ------------------------------------------------------------------

    /// <summary>
    /// 카드 1장을 사용한 뒤 호출한다. 한 요청에 여러 장이면 장마다 한 번.
    /// 공격은 방어에 막혀도 1회로 센다. 회복은 자신에게 써도 1회.
    /// </summary>
    /// <param name="target">공격 / 회복 / 약탈의 대상. 방어 / 보급은 null</param>
    private static void RaiseCardUsed(InGamePlayer user, BaseCard card, InGamePlayer? target)
    {
        user.RaiseCard(card.InstanceId);
        switch (card.CardType)
        {
            case CardType.Attack when target != null:
                user.RaiseAttack(target);
                break;
            case CardType.Heal when target != null:
                user.RaiseHeal(target);
                break;
        }
    }

    /// <summary>카드를 적용하며 생긴 일(약탈 성공, 피해, 기절)을 이벤트로 알린다. 카드 결과 알림을 보낸 뒤 호출한다.</summary>
    private void RaiseCardResults(CardContext context)
    {
        foreach (var (user, target) in context.Steals)
            user.RaiseSteal(target);
        foreach (var (user, target, amount) in context.Damages)
            target.RaiseDamage(user, amount);
        RaiseFaints(FaintedPlayers(context));
    }

    /// <summary>카드로 기절한 사람. 처리 순서로 낸 사람을 짐작할 수 없도록 참가자 순서로 돌려준다.</summary>
    private InGamePlayer[] FaintedPlayers(CardContext context) =>
        _gamePlayers.Values.Where(context.Fainted.Contains).ToArray();

    /// <summary>
    /// 기절 처리 후 호출한다. 동시에 처리된 기절(밤 결과 등)은 한 번에 넘긴다.
    /// 이번 라운드 첫 기절 묶음이면 전원 IsFirstInRound = true. (가장 먼저 기절 퀘스트 공동 달성)
    /// </summary>
    private void RaiseFaints(IReadOnlyList<InGamePlayer> fainted)
    {
        if (fainted.Count == 0)
            return;

        bool isFirst = !_roundHadFaint;
        _roundHadFaint = true;
        foreach (var gp in fainted)
            gp.RaiseFaint(isFirst);
    }
}
