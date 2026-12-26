using EdenBackend.Card;
using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.InGame.Quests;

namespace EdenBackend.Tests;

/// <summary>게임 중 퇴장. 나간 사람은 탈락하고, 그 사람을 기다리던 진행은 넘어간다.</summary>
public class LeaveTests
{
    [Theory]
    [InlineData(EliminateReason.Left)]
    [InlineData(EliminateReason.Disconnected)]
    public void 나가면_탈락하고_남은_사람에게_이유를_알린다(EliminateReason reason)
    {
        using var room = TestRoom.AtMorning();
        uint leaver = room.Others[^1], witness = room.Others[0];
        room.Leave(leaver, reason);

        var eliminated = Assert.Single(room.Received<PlayerEliminatedNotification>(witness));
        Assert.Equal((leaver, reason), (eliminated.playerId, eliminated.reason));
        Assert.DoesNotContain(leaver, room.PlayerIds);
        Assert.DoesNotContain(room.Received<RoomStateNotification>(witness)[^1].members, m => m.playerId == leaver);
    }

    [Fact]
    public void 턴인_사람이_나가면_다음_사람에게_넘어간다()
    {
        using var room = TestRoom.AtMorning();
        uint[] order = room.Received<MorningStartedNotification>(1)[0].turnOrder;
        room.Leave(order[0]);

        Assert.Equal(order[1], room.TurnPlayer);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 방어를_기다리는_중에_공격자나_대상이_나가면_공격을_버리고_공격자가_나갔을_때만_턴을_넘긴다(bool attackerLeaves)
    {
        using var room = TestRoom.AtMorning();
        uint attacker = room.TurnPlayer, target = room.Others[0], witness = room.Others[1];
        room.UseAtMorning(attacker, CardId.AttackCard, target);
        room.Leave(attackerLeaves ? attacker : target);

        Assert.Equal(attackerLeaves, attacker != room.TurnPlayer);
        room.Tick(5); // 남은 방어 타이머가 뒤늦게 실행되지 않는다
        Assert.Empty(room.Received<MorningAttackResultNotification>(witness));
        if (attackerLeaves)
            Assert.Equal(5, room[target].Hp);
    }

    [Fact]
    public void 밤에_마지막으로_남은_미제출자가_나가면_밤이_끝난다()
    {
        using var room = TestRoom.AtNight();
        for (uint id = 1; id <= 5; id++)
            room.Send(id, new UseNoCardNightRequest());
        Assert.Empty(room.Received<NightResultNotification>(1));

        room.Leave(6);
        Assert.Single(room.Received<NightResultNotification>(1));
    }

    [Fact]
    public void 밤에_카드를_내고_나가면_그_카드는_적용되지_않는다()
    {
        using var room = TestRoom.AtNight();
        room.SubmitAtNight(1, CardId.AttackCard, 2);
        room.Leave(1);
        room.EndNight();

        Assert.Equal(5, room[2].Hp);
    }

    [Fact]
    public void 달성한_뒤_나간_사람의_퀘스트는_정산에서_빠진다()
    {
        using var room = TestRoom.AtNight();
        room.SetQuest(6, new FirstFaintQuest());
        room[6].Hp = 1;
        room.SubmitAtNight(1, CardId.AttackCard, 6);
        room.EndNight();
        Assert.Single(room.Received<QuestCompletedNotification>(6));

        room.Leave(6);
        room.TickUntil<RoundResultNotification>();
        var result = room.Received<RoundResultNotification>(1)[^1];
        Assert.Empty(result.quests);
        Assert.DoesNotContain(result.scores, s => s.playerId == 6);
    }

    [Fact]
    public void 방장이_나가면_먼저_들어온_사람이_방장이_된다()
    {
        using var room = TestRoom.AtMorning();
        room.Leave(1);

        Assert.Equal(2u, room.Received<RoomStateNotification>(2)[^1].ownerId);
    }

    [Fact]
    public void 한_명만_남으면_우승자_없이_게임이_끝난다()
    {
        using var room = TestRoom.AtMorning();
        for (uint id = 2; id <= 5; id++)
            room.Leave(id);
        Assert.Empty(room.Received<GameEndedNotification>(1));

        room.Leave(6);
        Assert.Empty(Assert.Single(room.Received<GameEndedNotification>(1)).winnerIds);
        Assert.False(room.Received<RoomStateNotification>(1)[^1].isPlaying);
    }
}
