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

    // 아직 구현하지 않습니다.
    private void DoctorApplyStat(InGamePlayer target)
    {
        // TODO: 낮 밤 구현 이후 부활 기능 구현하기
    }
}