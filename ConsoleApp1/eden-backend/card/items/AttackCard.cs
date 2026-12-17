using EdenBackend.Card.Interfaces;

namespace EdenBackend.Card.Items;

public sealed class AttackCard() : BaseCard(CardId.AttackCard), IStat, ITimeBaseStatApplier
{
    public ushort Attack { get; set; } = 1;
    public ushort Heal { get; set; } = 0;

    public void ApplyStat(Player owner, Player target, Time time)
    {
        if (time == Time.Morning)
        {
            DefaultApplyStat(target);
            return;
        }

        switch (owner.Job)
        {
            case PlayerJob.MAFIA:
                MafiaApplyStat(target);
                break;
            default:
                NightApplyStat(target);
                break;
        }
    }

    private void DefaultApplyStat(Player target)
    {
        target.Hp -= Attack;
        if (target.Hp < 0)
        {
            target.Hp = 0;
        }
    }

    /// <summary>
    /// owner가 mafia일 때 적용됩니다.
    /// </summary>
    private void MafiaApplyStat(Player target)
    {
        target.Hp = 0;
    }

    private void NightApplyStat(Player target)
    {
        if (target.IsGuarded)
        {
            return;
        }

        DefaultApplyStat(target);
    }
}
