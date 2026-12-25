using EdenBackend.InGame;

namespace EdenBackend.Card.Items;

/// <summary>공격. 체력을 1 깎는다. 밤에 마피아가 쓰면 남은 체력을 모두 깎는다.</summary>
public sealed class AttackCard() : BaseCard(CardId.AttackCard)
{
    private const int Damage = 1;

    public override CardTarget TargetRule => CardTarget.OtherStanding;
    public override NightStep NightStep => NightStep.Attack;
    public override bool CanBeBlocked => true;

    public override void Apply(CardContext context)
    {
        bool isMafiaNight = context.IsNight && context.User.Job == PlayerJob.MAFIA;
        context.Damage(context.Target, isMafiaNight ? context.Target.Hp : Damage);
    }
}
