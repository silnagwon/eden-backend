using EdenBackend.Card;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;

namespace EdenBackend.Tests;

/// <summary>손패 지급과 버리기. 상한은 6장이고 자기 턴이 끝날 때 초과분을 버린다. (Game.Hand.cs)</summary>
public sealed class HandTests : IDisposable
{
    private readonly TestRoom _room = TestRoom.AtMorning();
    private readonly uint _user;

    public HandTests() => _user = _room.TurnPlayer;

    public void Dispose() => _room.Dispose();

    private uint[] GiveCards(int count) =>
        Enumerable.Range(0, count).Select(_ => _room.GiveCard(_user, CardId.HealCard)).ToArray();

    private void EndTurn() => _room.Send(_user, new EndTurnRequest());

    private void Discard(params uint[] ids) => _room.Send(_user, new DiscardCardRequest { cardInstanceIds = ids });

    [Fact]
    public void 라운드를_시작할_때_4장을_받고_본인에게만_내용이_간다()
    {
        using var room = new TestRoom();

        foreach (uint id in room.PlayerIds)
        {
            Assert.Equal(4, room[id].Cards.Count);
            var hand = Assert.Single(room.Received<HandUpdatedNotification>(id));
            Assert.Equal(room[id].Cards.Select(c => c.InstanceId), hand.cards.Select(c => c.cardInstanceId));
        }
    }

    [Fact]
    public void 손패가_6장이면_버리지_않고_턴을_끝낸다()
    {
        GiveCards(6);
        EndTurn();

        Assert.Empty(_room.Received<DiscardRequiredNotification>(_user));
        Assert.NotEqual(_user, _room.TurnPlayer);
    }

    [Fact]
    public void 초과하면_버리라고_요구하고_다_버려야_턴이_넘어간다()
    {
        uint[] ids = GiveCards(8);
        EndTurn();
        Assert.Equal(2u, Assert.Single(_room.Received<DiscardRequiredNotification>(_user)).count);
        Assert.Equal(_user, _room.TurnPlayer);

        Discard(ids[0]);
        Assert.Equal(_user, _room.TurnPlayer);

        Discard(ids[1]);
        Assert.NotEqual(_user, _room.TurnPlayer);
        Assert.Equal(ids[2..], _room[_user].Cards.Select(c => c.InstanceId));
    }

    [Fact]
    public void 초과분보다_많이_버리거나_중복되거나_없는_카드는_버릴_수_없다()
    {
        uint[] ids = GiveCards(8);
        EndTurn();

        Discard(ids[0], ids[1], ids[2]);
        Discard(ids[0], ids[0]);
        Discard(ids[0], 999);
        Discard();

        Assert.Equal(8, _room[_user].Cards.Count);
        Assert.Equal(_user, _room.TurnPlayer);
    }

    [Fact]
    public void 버리기를_기다리는_동안에는_카드를_쓸_수_없다()
    {
        uint[] ids = GiveCards(8);
        EndTurn();
        _room[_user].Hp = 2;
        _room.UseAtMorning(_user, (ids[0], _user));

        Assert.Equal(2, _room[_user].Hp);
        Assert.Equal(8, _room[_user].Cards.Count);
    }

    [Fact]
    public void 카드를_쓴_뒤에도_초과면_턴을_끝낼_때_버려야_한다()
    {
        uint[] ids = GiveCards(8);
        _room.UseAtMorning(_user, (ids[0], _user));
        Assert.Empty(_room.Received<DiscardRequiredNotification>(_user)); // 더 쓸 수 있으므로 아직 요구하지 않는다

        EndTurn();
        Assert.Equal(1u, Assert.Single(_room.Received<DiscardRequiredNotification>(_user)).count);
        Assert.Equal(_user, _room.TurnPlayer);
    }

    [Fact]
    public void 시간이_다_되면_무작위로_버려_6장을_남긴다()
    {
        uint[] ids = GiveCards(9);
        _room.TickUntil<TurnStartedNotification>();

        Assert.Equal(6, _room[_user].Cards.Count);
        Assert.All(_room[_user].Cards, c => Assert.Contains(c.InstanceId, ids));
        Assert.Equal(6, _room.Received<HandUpdatedNotification>(_user)[^1].cards.Length);
    }
}
