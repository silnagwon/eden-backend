using EdenBackend.Core.Dto;

namespace EdenBackend.InGame.Quests;

/// <summary>공격 카드 3회 이상 사용. 막혀도 1회, 한 요청에 여러 장이면 장마다 1회.</summary>
public sealed class UseAttackCardQuest : CountQuest
{
    public override QuestType Type => QuestType.UseAttackCard;
    public override int BonusScore => 2;
    protected override int Goal => 3;

    protected override void OnInitiate(InGamePlayer owner, IQuestContext context) => owner.OnAttack += HandleAttack;
    protected override void OnRelease(InGamePlayer owner) => owner.OnAttack -= HandleAttack;

    private void HandleAttack(AttackEventArgs e) => CountUp();
}
