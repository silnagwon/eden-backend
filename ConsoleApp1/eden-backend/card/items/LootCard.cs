namespace EdenBackend.Card.Items;

/// <summary>약탈. 대상의 손패에서 무작위 1장을 가져온다.</summary>
public sealed class LootCard() : BaseCard(CardId.LootCard)
{
    public override CardTarget TargetRule => CardTarget.OtherStanding;
    public override NightStep NightStep => NightStep.Steal;

    public override void Apply(CardContext context) => context.Steal(context.Target);
}
