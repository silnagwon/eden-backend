using EdenBackend.Core.Dto;

namespace EdenBackend.InGame.Quests;

/// <summary>약탈 2회 성공. 대상 손패에서 실제로 카드를 가져온 경우만 센다. (같은 대상 반복 가능)</summary>
public sealed class StealSuccessQuest : CountQuest
{
    public override QuestType Type => QuestType.StealSuccess;
    public override int BonusScore => 3;
    protected override int Goal => 2;

    protected override void OnInitiate(InGamePlayer owner, IQuestContext context) => owner.OnSteal += HandleSteal;
    protected override void OnRelease(InGamePlayer owner) => owner.OnSteal -= HandleSteal;

    private void HandleSteal(StealEventArgs e) => CountUp();
}
