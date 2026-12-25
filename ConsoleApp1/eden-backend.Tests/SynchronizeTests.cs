using EdenBackend.Card;
using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Core.Dto.Response;
using EdenBackend.InGame;
using EdenBackend.InGame.Quests;

namespace EdenBackend.Tests;

/// <summary>상태 재동기화. 현재 상태 전체를 주되, 비공개 정보는 본인 것만 준다. (Room.Sync.cs)</summary>
public class SynchronizeTests
{
    [Fact]
    public void 대기실에서는_방_상태만_주고_게임은_null_이다()
    {
        using var room = new TestRoom(start: false);
        int before = room.Received<RoomStateNotification>(2).Count;
        var response = room.Synchronize(2);

        Assert.Equal(Result.Ok, response.result);
        Assert.Null(response.game);
        Assert.Equal(before + 1, room.Received<RoomStateNotification>(2).Count);
    }

    [Fact]
    public void 아침에는_턴과_남은_시간을_준다()
    {
        using var room = TestRoom.AtMorning();
        room.Tick(5);
        room[2].Score = 7;
        room[2].Hp = 3;
        var game = room.Synchronize(1).game!;

        Assert.Equal((1u, 1u, GamePhase.Morning), (game.round, game.cycle, game.phase));
        Assert.Equal((room.TurnPlayer, 15u), (game.turnPlayerId, game.secondsLeft));
        Assert.Equal(room.Received<MorningStartedNotification>(1)[0].turnOrder, game.turnOrder);
        Assert.Equal(7u, game.scores.Single(s => s.playerId == 2).score);
        Assert.Equal(3u, game.hps.Single(h => h.playerId == 2).hp);
        Assert.Null(game.pendingAttack);
    }

    [Fact]
    public void 방어를_기다리는_동안에는_턴_시간이_멈춘다()
    {
        using var room = TestRoom.AtMorning();
        uint attacker = room.TurnPlayer, target = room.Others[0];
        room.Tick(5);
        room.UseAtMorning(attacker, CardId.AttackCard, target);
        room.Tick(2);
        var game = room.Synchronize(1).game!;

        Assert.Equal(15u, game.secondsLeft);
        Assert.Equal((attacker, target, 1u),
            (game.pendingAttack!.attackerId, game.pendingAttack.targetPlayerId, game.pendingAttack.secondsLeft));
    }

    [Fact]
    public void 버려야_할_장수는_턴인_본인에게만_보인다()
    {
        using var room = TestRoom.AtMorning();
        uint user = room.TurnPlayer;
        for (int i = 0; i < 8; i++)
            room.GiveCard(user, CardId.HealCard);
        room.Send(user, new EndTurnRequest());

        Assert.Equal(2u, room.Synchronize(user).game!.me!.discardCount);
        Assert.Equal(0u, room.Synchronize(room.Others[0]).game!.me!.discardCount);
    }

    [Fact]
    public void 밤에는_본인의_제출_여부와_비공개_정보를_준다()
    {
        using var room = TestRoom.AtNight();
        room[1].Job = room[2].Job = PlayerJob.MAFIA;
        room.SetQuest(1, new NeverFaintQuest());
        room.SubmitAtNight(1, CardId.DefenseCard);
        uint card = room.GiveCard(1, CardId.HealCard);
        var game = room.Synchronize(1).game!;

        Assert.Equal(GamePhase.Night, game.phase);
        Assert.Equal(0u, game.turnPlayerId);
        Assert.Empty(game.turnOrder);
        var me = game.me!;
        Assert.Equal(PlayerJob.MAFIA, me.job);
        Assert.Equal([1u, 2u], me.mafiaPlayerIds.Order());
        Assert.Equal(card, Assert.Single(me.cards).cardInstanceId);
        Assert.True(me.nightSubmitted);
        Assert.Equal(QuestType.NeverFaint, me.questType);
        Assert.False(me.questCompleted);
    }

    [Fact]
    public void 마피아가_아니면_마피아가_누구인지_알려_주지_않는다()
    {
        using var room = TestRoom.AtNight();
        room[1].Job = PlayerJob.MAFIA;
        var me = room.Synchronize(3).game!.me!;

        Assert.Equal(PlayerJob.CITIZEN, me.job);
        Assert.Empty(me.mafiaPlayerIds);
        Assert.False(me.nightSubmitted);
    }
}
