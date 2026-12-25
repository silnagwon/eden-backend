using EdenBackend.Card;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.InGame;

namespace EdenBackend.Tests;

/// <summary>밤 카드 처리. 순서는 방어 → 약탈 → 보급 → 회복 → 공격 → 기절. (Room.Night.cs)</summary>
public sealed class NightTests : IDisposable
{
    private readonly TestRoom _room = TestRoom.AtNight();

    public void Dispose() => _room.Dispose();

    [Fact]
    public void 시민의_공격은_체력을_1_깎는다()
    {
        _room.SubmitAtNight(1, CardId.AttackCard, targetId: 2);
        var result = _room.EndNight();

        Assert.Equal(4, _room[2].Hp);
        Assert.Empty(result.faintedPlayerIds);
        var effect = Assert.Single(result.effects);
        Assert.Equal((NightEffectType.Attacked, 2u, 1u), (effect.type, effect.targetPlayerId, effect.amount));
    }

    [Fact]
    public void 마피아의_공격은_바로_기절시키고_다음_최대_체력을_줄인다()
    {
        _room[1].Job = PlayerJob.MAFIA;
        _room.SubmitAtNight(1, CardId.AttackCard, targetId: 2);
        var result = _room.EndNight();

        Assert.Equal([2u], result.faintedPlayerIds);
        Assert.False(_room[2].IsStanding);
        Assert.Equal(4, _room[2].MaxHp);
    }

    [Fact]
    public void 방어는_나중에_낸_마피아의_공격부터_막는다()
    {
        _room[3].Job = PlayerJob.MAFIA;
        _room.SubmitAtNight(1, CardId.AttackCard, targetId: 2);
        _room.SubmitAtNight(3, CardId.AttackCard, targetId: 2);
        _room.SubmitAtNight(2, CardId.DefenseCard);
        var result = _room.EndNight();

        Assert.Equal(4, _room[2].Hp); // 시민의 공격만 맞음
        Assert.Equal([NightEffectType.Attacked, NightEffectType.AttackBlocked], result.effects.Select(e => e.type));
    }

    [Fact]
    public void 방어를_낸_사실은_결과에_드러나지_않는다()
    {
        _room.SubmitAtNight(2, CardId.DefenseCard);

        Assert.Empty(_room.EndNight().effects);
    }

    [Fact]
    public void 쓰이지_않은_방어는_다음_아침에_사라진다()
    {
        _room.SubmitAtNight(2, CardId.DefenseCard);
        _room.EndNight();
        Assert.Equal(1, _room[2].GuardCount);

        _room.TickUntil<MorningStartedNotification>();
        Assert.Equal(0, _room[2].GuardCount);
    }

    [Fact]
    public void 의사의_회복을_받으면_마피아의_공격에도_체력_1로_버틴다()
    {
        _room[1].Job = PlayerJob.MAFIA;
        _room[3].Job = PlayerJob.DOCTOR;
        _room.SubmitAtNight(1, CardId.AttackCard, targetId: 2);
        _room.SubmitAtNight(3, CardId.HealCard, targetId: 2);
        var result = _room.EndNight();

        Assert.Equal(1, _room[2].Hp);
        Assert.Empty(result.faintedPlayerIds);
    }

    [Fact]
    public void 의사가_아닌_사람의_회복은_마피아의_공격을_막지_못한다()
    {
        _room[1].Job = PlayerJob.MAFIA;
        _room.SubmitAtNight(1, CardId.AttackCard, targetId: 2);
        _room.SubmitAtNight(3, CardId.HealCard, targetId: 2);

        Assert.Equal([2u], _room.EndNight().faintedPlayerIds);
    }

    [Fact]
    public void 회복은_먼저_낸_공격보다도_먼저_처리된다()
    {
        _room[2].Hp = 1;
        _room.SubmitAtNight(1, CardId.AttackCard, targetId: 2);
        _room.SubmitAtNight(3, CardId.HealCard, targetId: 2);
        var result = _room.EndNight();

        Assert.Equal(1, _room[2].Hp);
        Assert.Empty(result.faintedPlayerIds);
    }

    [Fact]
    public void 약탈은_보급보다_먼저라_보급으로_받을_카드는_빼앗지_못한다()
    {
        _room.SubmitAtNight(2, CardId.DistributionCard); // 내고 나면 손패가 비어 있다
        _room.SubmitAtNight(1, CardId.LootCard, targetId: 2);
        var result = _room.EndNight();

        Assert.Empty(_room[1].Cards);
        Assert.Equal(2, _room[2].Cards.Count);
        Assert.Empty(result.effects);
    }

    [Fact]
    public void 약탈하면_대상의_카드_1장을_가져온다()
    {
        uint cardId = _room.GiveCard(2, CardId.HealCard);
        _room.SubmitAtNight(1, CardId.LootCard, targetId: 2);
        _room.EndNight();

        Assert.Equal(cardId, Assert.Single(_room[1].Cards).InstanceId);
        Assert.Empty(_room[2].Cards);
    }

    [Fact]
    public void 같은_밤에_기절해도_낸_카드는_적용된다()
    {
        _room[1].Job = PlayerJob.MAFIA;
        _room.SubmitAtNight(1, CardId.AttackCard, targetId: 2);
        _room.SubmitAtNight(2, CardId.AttackCard, targetId: 3);
        _room.EndNight();

        Assert.False(_room[2].IsStanding);
        Assert.Equal(4, _room[3].Hp);
    }

    [Fact]
    public void 자신을_공격하는_제출은_무시되고_다시_낼_수_있다()
    {
        _room.SubmitAtNight(1, CardId.AttackCard, targetId: 1);
        Assert.Single(_room[1].Cards); // 카드를 잃지 않음

        _room.SubmitAtNight(1, CardId.AttackCard, targetId: 2);
        _room.EndNight();

        Assert.Equal(5, _room[1].Hp);
        Assert.Equal(4, _room[2].Hp);
    }

    [Theory]
    [InlineData(PlayerJob.MAFIA, true)]
    [InlineData(PlayerJob.DOCTOR, false)]
    public void 경찰_조사_결과는_본인에게만_가고_그_밤에는_카드를_낼_수_없다(PlayerJob targetJob, bool isMafia)
    {
        _room[1].Job = PlayerJob.POLICE;
        _room[2].Job = targetJob;
        uint discard = _room.GiveCard(1, CardId.HealCard);
        _room.Send(1, new UsePoliceActiveRequest { discardCardInstanceId = discard, targetPlayerId = 2 });
        Assert.Empty(_room[1].Cards);

        var result = Assert.Single(_room.Received<PoliceResultNotification>(1));
        Assert.Equal((2u, isMafia), (result.targetPlayerId, result.isMafia));
        for (uint id = 2; id <= 6; id++)
            Assert.Empty(_room.Received<PoliceResultNotification>(id));

        _room.SubmitAtNight(1, CardId.AttackCard, targetId: 3);
        _room.EndNight();
        Assert.Equal(5, _room[3].Hp);
    }

    [Fact]
    public void 경찰이_아니면_조사할_수_없다()
    {
        uint discard = _room.GiveCard(1, CardId.HealCard);
        _room.Send(1, new UsePoliceActiveRequest { discardCardInstanceId = discard, targetPlayerId = 2 });

        Assert.Empty(_room.Received<PoliceResultNotification>(1));
        Assert.Single(_room[1].Cards);
    }
}
