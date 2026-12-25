namespace EdenBackend.Card.Items;

/// <summary>보급. 카드 2장을 받는다.</summary>
public sealed class DistributionCard() : BaseCard(CardId.DistributionCard)
{
    private const int DrawCount = 2;

    public override CardTarget TargetRule => CardTarget.None;
    public override NightStep NightStep => NightStep.Supply;

    public override void Apply(CardContext context) => context.Draw(DrawCount);
}
