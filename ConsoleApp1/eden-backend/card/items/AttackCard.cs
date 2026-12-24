using EdenBackend.Card.Interfaces;
using EdenBackend.Core.Dto.Response;
using EdenBackend.InGame;

namespace EdenBackend.Card.Items;

public sealed class AttackCard() : BaseCard(CardId.AttackCard), IStat, IPhaseStatApplier
{
    public ushort Attack { get; set; } = 1;
    public ushort Heal { get; set; } = 0;

    public void ApplyStat(InGamePlayer owner, InGamePlayer target, GamePhase phase)
    {
        if (target.GuardCount > 0)
        {
            target.GuardCount--;
            return;
        }
        
        if (phase == GamePhase.Morning)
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
                DefaultApplyStat(target);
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
        target.Hp = 0;
    }
}
