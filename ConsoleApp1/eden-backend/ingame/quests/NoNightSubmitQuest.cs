using EdenBackend.Core.Dto;

namespace EdenBackend.InGame.Quests;

/// <summary>밤에 카드를 한 번도 제출하지 않음. 라운드가 끝나야 판정된다.</summary>
public sealed class NoNightSubmitQuest : Quest
{
    private bool _submitted;

    public override QuestType Type => QuestType.NoNightSubmit;
    public override int BonusScore => 2;

    protected override void OnInitiate(InGamePlayer owner, IQuestContext context)
    {
        owner.OnNightSubmit += HandleNightSubmit;
        owner.OnRoundEnd += HandleRoundEnd;
    }

    protected override void OnRelease(InGamePlayer owner)
    {
        owner.OnNightSubmit -= HandleNightSubmit;
        owner.OnRoundEnd -= HandleRoundEnd;
    }

    private void HandleNightSubmit(NightSubmitEventArgs e)
    {
        if (e.CardCount > 0)
            _submitted = true;
    }

    private void HandleRoundEnd()
    {
        if (!_submitted)
            Complete();
    }
}
