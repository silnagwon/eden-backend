using EdenBackend.Card;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.InGame;

namespace EdenBackend.Tests;

/// <summary>카드 등록과 확장. 새 카드는 게임 진행 코드를 고치지 않고 추가할 수 있어야 한다. (BaseCard.cs, CardContext.cs)</summary>
public sealed class CardTests
{
    public static TheoryData<CardId> AllCardIds => new(Enum.GetValues<CardId>());

    [Theory]
    [MemberData(nameof(AllCardIds))]
    public void 모든_CardId_는_카드로_등록되어_있다(CardId cardId) =>
        Assert.Equal(cardId, new CardManager().CreateCard(cardId).CardId);

    [Theory]
    [MemberData(nameof(AllCardIds))]
    public void 막을_수_있는_카드는_대상이_있다(CardId cardId)
    {
        var card = new CardManager().CreateCard(cardId);

        Assert.True(!card.CanBeBlocked || card.TargetRule != CardTarget.None);
    }

    /// <summary>게임이 모르는 새 카드. 피해 2 를 주고 카드 1장을 뽑는다.</summary>
    private sealed class NewAttackCard() : BaseCard((CardId)199)
    {
        public override CardTarget TargetRule => CardTarget.OtherStanding;
        public override NightStep NightStep => NightStep.Attack;
        public override bool CanBeBlocked => true;

        public override void Apply(CardContext context)
        {
            context.Damage(context.Target, 2);
            context.Draw(1);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void 새_카드는_아침에_동작하고_막히면_효과가_전혀_없다(bool blocked)
    {
        using var room = TestRoom.AtMorning();
        uint user = room.TurnPlayer, target = room.Others[0];
        room.UseAtMorning(user, (room.GiveCard(user, new NewAttackCard()), target));

        uint defense = room.GiveCard(target, CardId.DefenseCard);
        room.Send(target, new GuardAttackMorningRequest { useDefense = blocked, cardInstanceId = defense });

        Assert.Equal(blocked ? 5 : 3, room[target].Hp);
        Assert.Equal(blocked ? 0 : 1, room[user].Cards.Count);
        Assert.Equal(room[user].Cards.Count, room.Received<HandUpdatedNotification>(user)[^1].cards.Length);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void 새_카드는_밤에_동작하고_막히면_효과가_전혀_없다(bool blocked)
    {
        using var room = TestRoom.AtNight();
        if (blocked)
            room.SubmitAtNight(2, CardId.DefenseCard);
        room.SubmitAtNight(1, new NewAttackCard(), targetId: 2);
        var effect = Assert.Single(room.EndNight().effects);

        Assert.Equal(blocked ? NightEffectType.AttackBlocked : NightEffectType.Attacked, effect.type);
        Assert.Equal(blocked ? 5 : 3, room[2].Hp);
        Assert.Equal(blocked ? 0 : 1, room[1].Cards.Count);
    }
}
