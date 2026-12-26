using EdenBackend.Card;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.InGame;

namespace EdenBackend.Tests;

/// <summary>아침 턴, 카드 사용, 방어. (Game.Morning.cs, Game.cs)</summary>
public sealed class MorningTests : IDisposable
{
    private const int TurnSeconds = 20;
    private const int GuardSeconds = 3;

    private readonly TestRoom _room = TestRoom.AtMorning();
    private readonly uint _user;   // 지금 턴인 사람
    private readonly uint _target; // 다른 사람

    public MorningTests()
    {
        _user = _room.TurnPlayer;
        _target = _room.Others[0];
    }

    public void Dispose() => _room.Dispose();

    private void Guard(uint playerId, uint? cardId) =>
        _room.Send(playerId, new GuardAttackMorningRequest { useDefense = cardId != null, cardInstanceId = cardId });

    private MorningAttackResultNotification AttackResult() =>
        Assert.Single(_room.Received<MorningAttackResultNotification>(1));

    // ---- 턴 ----

    [Fact]
    public void 시간이_지나면_턴이_순서대로_넘어가고_새_턴인_사람은_2장을_받는다()
    {
        uint[] order = Assert.Single(_room.Received<MorningStartedNotification>(1)).turnOrder;
        Assert.Equal(order[0], _user);

        _room.Tick(TurnSeconds - 1);
        Assert.Equal(order[0], _room.TurnPlayer);
        _room.Tick();
        Assert.Equal(order[1], _room.TurnPlayer);
        Assert.Equal(2, _room[order[1]].Cards.Count);
    }

    [Fact]
    public void 기절한_사람의_턴은_건너뛴다()
    {
        uint[] order = Assert.Single(_room.Received<MorningStartedNotification>(1)).turnOrder;
        _room[order[1]].Hp = 0;
        _room.Send(_user, new EndTurnRequest());

        Assert.Equal(order[2], _room.TurnPlayer);
    }

    [Fact]
    public void 다음_아침에는_시작하는_사람이_한_칸_밀린다()
    {
        _room.TickUntil<MorningStartedNotification>();
        var mornings = _room.Received<MorningStartedNotification>(1);

        Assert.Equal([.. mornings[0].turnOrder[1..], mornings[0].turnOrder[0]], mornings[1].turnOrder);
    }

    [Fact]
    public void 자기_턴이_아니면_카드도_턴_종료도_무시된다()
    {
        _room.UseAtMorning(_target, CardId.HealCard, _target);
        _room.Send(_target, new EndTurnRequest());

        Assert.Single(_room[_target].Cards);
        Assert.Equal(5, _room[_target].Hp);
        Assert.Equal(_user, _room.TurnPlayer);
    }

    // ---- 카드 사용 ----

    [Fact]
    public void 회복하면_전원에게_공개되고_턴은_이어진다()
    {
        _room[_target].Hp = 2;
        _room.UseAtMorning(_user, CardId.HealCard, _target);

        Assert.Equal(3, _room[_target].Hp);
        foreach (uint id in _room.PlayerIds)
        {
            var used = Assert.Single(_room.Received<MorningCardUsedNotification>(id));
            Assert.Equal((_user, CardId.HealCard, _target, 3u), (used.playerId, used.cardId, used.targetPlayerId, used.targetHp));
        }
        Assert.Equal(_user, _room.TurnPlayer);
    }

    [Fact]
    public void 한_번에_여러_장을_쓸_수_있다()
    {
        _room[_user].Hp = 2;
        _room.UseAtMorning(_user,
            (_room.GiveCard(_user, CardId.HealCard), _user),
            (_room.GiveCard(_user, CardId.HealCard), _user),
            (_room.GiveCard(_user, CardId.DistributionCard), 0));

        Assert.Equal(4, _room[_user].Hp);
        Assert.Equal(2, _room[_user].Cards.Count); // 보급으로 받은 2장
    }

    [Fact]
    public void 보급으로_받은_카드를_같은_턴에_쓸_수_있다()
    {
        _room.UseAtMorning(_user, CardId.DistributionCard);
        Assert.Equal(2, _room[_user].Cards.Count);

        // 받은 카드는 무작위라, 어떤 카드가 와도 쓸 수 있도록 공격과 방어가 아닌 것으로 바꿔 놓는다
        uint received = _room[_user].Cards[0].InstanceId;
        var heal = new CardManager().CreateCard(CardId.HealCard);
        heal.InstanceId = received;
        _room[_user].Cards[0] = heal;
        _room[_user].Hp = 2;
        _room.UseAtMorning(_user, (received, _user));

        Assert.Equal(3, _room[_user].Hp);
        Assert.Single(_room[_user].Cards);
        Assert.Equal(_user, _room.TurnPlayer);
    }

    [Fact]
    public void 약탈한_카드를_같은_턴에_쓸_수_있다()
    {
        uint stolen = _room.GiveCard(_target, CardId.HealCard);
        _room[_user].Hp = 2;
        _room.UseAtMorning(_user, CardId.LootCard, _target);
        _room.UseAtMorning(_user, (stolen, _user));

        Assert.Equal(3, _room[_user].Hp);
        Assert.Empty(_room[_user].Cards);
    }

    [Fact]
    public void 카드를_써도_턴_시간은_늘어나지_않고_턴_종료를_보내면_바로_넘어간다()
    {
        _room.Tick(TurnSeconds - 1);
        _room.UseAtMorning(_user, CardId.HealCard, _user);
        Assert.Equal(_user, _room.TurnPlayer);
        _room.Tick();
        uint next = _room.TurnPlayer;
        Assert.NotEqual(_user, next);

        _room.UseAtMorning(next, CardId.HealCard, next);
        _room.Send(next, new EndTurnRequest());
        Assert.NotEqual(next, _room.TurnPlayer);
    }

    [Fact]
    public void 약탈하면_대상의_카드_1장을_가져온다()
    {
        uint cardId = _room.GiveCard(_target, CardId.HealCard);
        _room.UseAtMorning(_user, CardId.LootCard, _target);

        Assert.Equal(cardId, Assert.Single(_room[_user].Cards).InstanceId);
        Assert.DoesNotContain(_room[_target].Cards, c => c.InstanceId == cardId);
    }

    [Fact]
    public void 손패가_없는_사람을_약탈해도_카드는_쓴_것으로_친다()
    {
        _room.UseAtMorning(_user, CardId.LootCard, _target);

        Assert.Empty(_room[_user].Cards);
        Assert.Single(_room.Received<MorningCardUsedNotification>(1));
    }

    public static TheoryData<string> InvalidUses => ["빈 요청", "방어 카드", "공격 2장", "같은 카드 중복", "없는 카드", "자신을 공격", "기절한 대상"];

    [Theory]
    [MemberData(nameof(InvalidUses))]
    public void 하나라도_잘못된_요청은_통째로_무시되고_턴이_유지된다(string name)
    {
        _room[_user].Hp = 2;
        uint fainted = _room.Others[1];
        _room[fainted].Hp = 0;
        uint heal = _room.GiveCard(_user, CardId.HealCard);
        uint attack = _room.GiveCard(_user, CardId.AttackCard);
        uint attack2 = _room.GiveCard(_user, CardId.AttackCard);
        uint defense = _room.GiveCard(_user, CardId.DefenseCard);

        _room.UseAtMorning(_user, name switch
        {
            "빈 요청" => [],
            "방어 카드" => [(heal, _user), (defense, 0)],
            "공격 2장" => [(heal, _user), (attack, _target), (attack2, _target)],
            "같은 카드 중복" => [(heal, _user), (heal, _user)],
            "없는 카드" => [(heal, _user), (999, _target)],
            "자신을 공격" => [(heal, _user), (attack, _user)],
            _ => [(heal, _user), (attack, fainted)],
        });

        Assert.Equal(2, _room[_user].Hp);
        Assert.Equal(4, _room[_user].Cards.Count);
        Assert.Empty(_room.Received<MorningCardUsedNotification>(1));
        Assert.Empty(_room.Received<AttackGuardGuideNotification>(_target));
        Assert.Equal(_user, _room.TurnPlayer);
    }

    // ---- 공격과 방어 ----

    [Fact]
    public void 공격하면_대상에게만_방어할지_묻고_턴은_기다린다()
    {
        _room.UseAtMorning(_user, CardId.AttackCard, _target);

        foreach (uint id in _room.PlayerIds)
            Assert.Equal(id == _target ? 1 : 0, _room.Received<AttackGuardGuideNotification>(id).Count);
        Assert.Equal(5, _room[_target].Hp);
        Assert.Equal(_user, _room.TurnPlayer);
    }

    [Fact]
    public void 방어_카드를_내면_피해가_없고_카드를_쓴다()
    {
        uint defense = _room.GiveCard(_target, CardId.DefenseCard);
        _room.UseAtMorning(_user, CardId.AttackCard, _target);
        Guard(_target, defense);

        Assert.True(AttackResult().blocked);
        Assert.Equal(5, _room[_target].Hp);
        Assert.DoesNotContain(_room[_target].Cards, c => c.InstanceId == defense);
        Assert.Equal(_user, _room.TurnPlayer);
    }

    [Fact]
    public void 방어하지_않겠다고_하면_바로_피해를_받는다()
    {
        _room.UseAtMorning(_user, CardId.AttackCard, _target);
        Guard(_target, null);

        Assert.False(AttackResult().blocked);
        Assert.Equal(4, _room[_target].Hp);
    }

    [Fact]
    public void 반응_시간이_지나면_피해를_받는다()
    {
        _room.UseAtMorning(_user, CardId.AttackCard, _target);
        _room.Tick(GuardSeconds - 1);
        Assert.Equal(5, _room[_target].Hp);

        _room.Tick();
        Assert.Equal(4, _room[_target].Hp);
        Assert.Equal(_user, _room.TurnPlayer);
    }

    [Fact]
    public void 공격이_끝나면_멈췄던_시간만큼_턴이_이어지고_다른_카드를_쓸_수_있다()
    {
        _room[_user].Hp = 2;
        _room.Tick(5);
        _room.UseAtMorning(_user, CardId.AttackCard, _target);
        _room.Tick(GuardSeconds);

        _room.UseAtMorning(_user, CardId.HealCard, _user);
        Assert.Equal(3, _room[_user].Hp);

        _room.Tick(TurnSeconds - 5 - 1);
        Assert.Equal(_user, _room.TurnPlayer);
        _room.Tick();
        Assert.NotEqual(_user, _room.TurnPlayer);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 공격은_막혔더라도_턴마다_한_번만_할_수_있다(bool blocked)
    {
        uint defense = _room.GiveCard(_target, CardId.DefenseCard);
        _room.UseAtMorning(_user, CardId.AttackCard, _target);
        Guard(_target, blocked ? defense : null);
        int hp = _room[_target].Hp;

        uint second = _room.GiveCard(_user, CardId.AttackCard);
        _room.UseAtMorning(_user, (second, _target));

        Assert.Single(_room.Received<AttackGuardGuideNotification>(_target));
        Assert.Equal(hp, _room[_target].Hp);
        Assert.Contains(_room[_user].Cards, c => c.InstanceId == second);
        Assert.Equal(_user, _room.TurnPlayer);
    }

    [Fact]
    public void 공격_제한은_다음_사람의_턴에_풀린다()
    {
        _room.UseAtMorning(_user, CardId.AttackCard, _target);
        Guard(_target, null);
        _room.Send(_user, new EndTurnRequest());

        uint next = _room.TurnPlayer;
        Assert.NotEqual(_user, next);
        _room.UseAtMorning(next, CardId.AttackCard, _user);

        Assert.Single(_room.Received<AttackGuardGuideNotification>(_user));
    }

    [Fact]
    public void 방어를_기다리는_동안에는_카드도_턴_종료도_무시된다()
    {
        _room[_user].Hp = 2;
        _room.UseAtMorning(_user, CardId.AttackCard, _target);
        _room.UseAtMorning(_user, CardId.HealCard, _user);
        _room.Send(_user, new EndTurnRequest());

        Assert.Equal(2, _room[_user].Hp);
        Assert.Single(_room[_user].Cards);
        Assert.Equal(_user, _room.TurnPlayer);
    }

    [Fact]
    public void 다른_사람이_대신_막거나_방어가_아닌_카드로_막을_수_없다()
    {
        uint other = _room.Others[1];
        uint othersDefense = _room.GiveCard(other, CardId.DefenseCard);
        uint heal = _room.GiveCard(_target, CardId.HealCard);
        _room.UseAtMorning(_user, CardId.AttackCard, _target);

        Guard(other, othersDefense);
        Guard(_target, othersDefense);
        Guard(_target, heal);

        Assert.Empty(_room.Received<MorningAttackResultNotification>(1)); // 아직 기다리는 중
        Assert.Contains(_room[other].Cards, c => c.InstanceId == othersDefense);
        Assert.Contains(_room[_target].Cards, c => c.InstanceId == heal);
    }

    [Fact]
    public void 아침에는_마피아의_공격도_1만_깎는다()
    {
        _room[_user].Job = PlayerJob.MAFIA;
        _room.UseAtMorning(_user, CardId.AttackCard, _target);
        Guard(_target, null);

        Assert.Equal(4, _room[_target].Hp);
    }

    [Fact]
    public void 체력이_1인_사람이_맞으면_기절하고_다음_최대_체력이_줄어든다()
    {
        _room[_target].Hp = 1;
        _room.UseAtMorning(_user, CardId.AttackCard, _target);
        Guard(_target, null);

        Assert.False(_room[_target].IsStanding);
        Assert.Equal(0u, AttackResult().targetHp);
        Assert.Equal(4, _room[_target].MaxHp);
    }
}
