using EdenBackend.Card.Interfaces;
using EdenBackend.InGame;

namespace EdenBackend.Card.Items;

public sealed class HealCard() : BaseCard(CardId.HealCard), IStat, ITimeBaseStatApplier
{
    public ushort Attack { get; set; } = 0;
    public ushort Heal { get; set; } = 1;

    public void ApplyStat(InGamePlayer owner, InGamePlayer target, Time time)
    {
        if (time == Time.Morning)
        {
            DefaultApplyStat(target);
            return;
        }

        switch (owner.Job)
        {
            case PlayerJob.DOCTOR:
                DoctorApplyStat(target);
                break;
            default:
                DefaultApplyStat(target);
                break;
        }
    }

    private void DefaultApplyStat(InGamePlayer target)
    {
        if (target.Hp == 0)
        {
            return;
        }
        target.Hp += Heal;
    }

    // 회복량은 같습니다. 그 밤에 기절하지 않게 하는 패시브는 공격과 함께 판정해야 해서 Room.Night.cs 에 있습니다.
    private void DoctorApplyStat(InGamePlayer target)
    {
        DefaultApplyStat(target);
    }
}