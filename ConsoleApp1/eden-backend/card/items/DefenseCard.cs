namespace EdenBackend.Card.Items;

/// <summary>방어. 아침에는 공격받을 때 내서 막고, 밤에는 미리 내서 그 밤의 공격 1회를 막는다.</summary>
public sealed class DefenseCard() : BaseCard(CardId.DefenseCard)
{
    public override CardTarget TargetRule => CardTarget.None;
    public override NightStep NightStep => NightStep.Guard;
    public override bool BlocksAttack => true;

    public override void Apply(CardContext context) => context.Guard();
}
