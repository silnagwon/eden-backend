using EdenBackend.InGame;

namespace EdenBackend.Card.Items;

/// <summary>회복. 체력을 1 늘린다. 밤에 의사에게 받은 사람은 그 밤에 기절하지 않는다.</summary>
public sealed class HealCard() : BaseCard(CardId.HealCard)
{
    private const int Amount = 1;

    public override CardTarget TargetRule => CardTarget.AnyStanding;
    public override NightStep NightStep => NightStep.Heal;

    public override void Apply(CardContext context)
    {
        context.Heal(context.Target, Amount);
        if (context.IsNight && context.User.Job == PlayerJob.DOCTOR)
            context.ProtectFromFaint(context.Target);
    }
}
