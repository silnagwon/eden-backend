using EdenBackend.Card.Interfaces;
using EdenBackend.InGame;

namespace EdenBackend.Card.Items;

public sealed class AttackCard() : BaseCard(CardId.AttackCard), IStat, ITimeBaseStatApplier
{
    public ushort Attack { get; set; } = 1;
    public ushort Heal { get; set; } = 0;

    public void ApplyStat(InGamePlayer owner, InGamePlayer target, Time time)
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

    private void DefaultApplyStat(InGamePlayer target)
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
    private void MafiaApplyStat(InGamePlayer target)
    {
        if (target.IsGuarded)
        {
            target.IsGuarded = false; // 마피아의 공격도 방어로 막힌다
            return;
        }

        target.Hp = 0;
    }

    private void NightApplyStat(InGamePlayer target)
    {
        if (target.IsGuarded)
        {
            target.IsGuarded = false; // 방어는 공격 1회만 막는다
            return;
        }

        DefaultApplyStat(target);
    }
}
