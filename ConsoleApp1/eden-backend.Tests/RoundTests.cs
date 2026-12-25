using EdenBackend.Card;
using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.InGame;
using EdenBackend.InGame.Quests;

namespace EdenBackend.Tests;

/// <summary>라운드 시작, 점수 정산, 다음 라운드, 우승. (Room.Game.cs, Room.Quest.cs)</summary>
public sealed class RoundTests : IDisposable
{
    private readonly TestRoom _room = TestRoom.AtNight();

    public void Dispose() => _room.Dispose();

    private RoundResultNotification FinishRound()
    {
        _room.TickUntil<RoundResultNotification>();
        return Assert.Single(_room.Received<RoundResultNotification>(1));
    }

    private static Dictionary<uint, uint> ScoresOf(PlayerScore[] scores) => scores.ToDictionary(s => s.playerId, s => s.score);

    [Fact]
    public void 직업은_본인에게만_가고_마피아만_동료를_안다()
    {
        using var room = new TestRoom();
        uint mafia = room.PlayerIds.Single(id => room[id].Job == PlayerJob.MAFIA);

        foreach (uint id in room.PlayerIds)
        {
            var assigned = Assert.Single(room.Received<JobAssignedNotification>(id));
            Assert.Equal(room[id].Job, assigned.job);
            Assert.Equal(id == mafia ? [mafia] : [], assigned.mafiaPlayerIds);
        }
    }

    [Fact]
    public void 전원에게_퀘스트가_하나씩_배정된다()
    {
        using var room = new TestRoom();

        foreach (uint id in room.PlayerIds)
            Assert.Equal(Assert.Single(room[id].Quests).Type, Assert.Single(room.Received<QuestAssignedNotification>(id)).questType);
    }

    [Fact]
    public void 아침과_밤을_3번_돌면_정산한다()
    {
        FinishRound();

        Assert.Equal([1u, 2u, 3u], _room.Received<MorningStartedNotification>(1).Select(m => m.cycle));
        Assert.Equal([1u, 2u, 3u], _room.Received<NightStartedNotification>(1).Select(n => n.cycle));
    }

    [Fact]
    public void 이긴_팀은_기절했어도_2점을_받고_진_팀은_받지_않는다()
    {
        _room[1].Job = PlayerJob.MAFIA;
        _room[2].Hp = 0;
        var result = FinishRound();

        Assert.Equal(Team.Citizen, result.winnerTeam);
        var scores = ScoresOf(result.scores);
        Assert.Equal(0u, scores[1]);
        for (uint id = 2; id <= 6; id++)
            Assert.Equal(2u, scores[id]);
    }

    [Fact]
    public void 서브_퀘스트_점수가_팀_점수와_함께_더해지고_달성_내역이_공개된다()
    {
        _room.SetQuest(1, new NeverFaintQuest());
        _room.SetQuest(2, new StealSuccessQuest()); // 달성하지 못함
        var result = FinishRound();

        var quest = Assert.Single(result.quests);
        Assert.Equal((1u, QuestType.NeverFaint, 3u), (quest.playerId, quest.questType, quest.bonusScore));
        Assert.Equal(5u, ScoresOf(result.scores)[1]);
        Assert.Equal(2u, ScoresOf(result.scores)[2]);
        Assert.Single(_room.Received<QuestCompletedNotification>(1));
        Assert.Empty(_room.Received<QuestCompletedNotification>(3));
    }

    [Fact]
    public void 같은_밤에_함께_기절하면_가장_먼저_기절을_공동_달성한다()
    {
        foreach (uint id in new uint[] { 1, 2, 3 })
            _room.SetQuest(id, new FirstFaintQuest());
        _room[1].Hp = _room[2].Hp = 1;
        _room.SubmitAtNight(4, CardId.AttackCard, 1);
        _room.SubmitAtNight(5, CardId.AttackCard, 2);
        _room.EndNight();

        Assert.True(_room[1].Quests[0].IsCompleted);
        Assert.True(_room[2].Quests[0].IsCompleted);

        // 다음 밤에 기절한 사람은 첫 기절이 아니다
        _room.TickUntil<NightStartedNotification>();
        _room[3].Hp = 1;
        _room.SubmitAtNight(4, CardId.AttackCard, 3);
        _room.EndNight();
        Assert.False(_room[3].IsStanding);
        Assert.False(_room[3].Quests[0].IsCompleted);
    }

    [Fact]
    public void 카드_사용이_퀘스트로_이어진다()
    {
        _room.SetQuest(1, new NoNightSubmitQuest());
        _room.SetQuest(2, new NoNightSubmitQuest());
        _room.SubmitAtNight(1, CardId.HealCard, 1);
        _room.EndNight();
        var result = FinishRound();

        Assert.Equal([2u], result.quests.Select(q => q.playerId));
    }

    [Fact]
    public void 우승자가_없으면_다음_라운드에서_기절자가_줄어든_체력으로_돌아온다()
    {
        _room[2].Hp = 1;
        _room.SubmitAtNight(1, CardId.AttackCard, 2);
        _room.EndNight();
        FinishRound();
        _room.TickUntil<RoundStartedNotification>();

        var round = _room.Received<RoundStartedNotification>(1)[^1];
        Assert.Equal(2u, round.round);
        Assert.Equal(4u, round.hps.Single(h => h.playerId == 2).hp);
        Assert.Equal(5u, round.hps.Single(h => h.playerId == 1).hp);
        Assert.All(_room.PlayerIds, id => Assert.Equal(4, _room[id].Cards.Count));
        Assert.Empty(_room.Received<GameEndedNotification>(1));
    }

    [Fact]
    public void 정산_후_15점이_되면_우승하고_대기실로_돌아간다()
    {
        _room[3].Score = 13;
        FinishRound();

        var ended = Assert.Single(_room.Received<GameEndedNotification>(1));
        Assert.Equal([3u], ended.winnerIds);
        Assert.Equal(15u, ScoresOf(ended.scores)[3]);
        var state = _room.Received<RoomStateNotification>(1)[^1];
        Assert.False(state.isPlaying);
        Assert.All(state.members, m => Assert.False(m.isReady));
    }

    [Fact]
    public void 동점이면_정산_전_점수가_높은_사람이_우승한다()
    {
        _room[1].Score = 14; // 팀 보너스로 16
        _room[2].Score = 13; // 진 팀이지만 퀘스트로 16
        _room[2].Job = PlayerJob.MAFIA;
        _room.SetQuest(2, new NeverFaintQuest());
        FinishRound();

        var ended = Assert.Single(_room.Received<GameEndedNotification>(1));
        Assert.Equal(16u, ScoresOf(ended.scores)[2]);
        Assert.Equal([1u], ended.winnerIds);
    }
}
