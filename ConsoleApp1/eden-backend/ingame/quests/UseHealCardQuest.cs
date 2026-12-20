using EdenBackend.Core.Dto;

namespace EdenBackend.InGame.Quests;

/// <summary>회복 카드 3회 이상 사용. 한 요청에 여러 장이면 장마다 1회.</summary>
public sealed class UseHealCardQuest : Quest
{
    private const int Goal = 3;
    private int _count;

    public override QuestType Type => QuestType.UseHealCard;
    public override int BonusScore => 2;

    protected override void OnInitiate(InGamePlayer owner, IQuestContext context) => owner.OnHeal += HandleHeal;
    protected override void OnRelease(InGamePlayer owner) => owner.OnHeal -= HandleHeal;

    private void HandleHeal(HealEventArgs e)
    {
        if (++_count >= Goal)
            Complete();
    }
}
