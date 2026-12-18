using EdenBackend.Core.Dto;

namespace EdenBackend.InGame.Quests;

/// <summary>한 번도 기절하지 않고 라운드 종료. 라운드가 끝나야 판정된다.</summary>
public sealed class NeverFaintQuest : Quest
{
    private bool _fainted;

    public override QuestType Type => QuestType.NeverFaint;
    public override int BonusScore => 3;

    protected override void OnInitiate(InGamePlayer owner, IQuestContext context)
    {
        owner.OnFaint += HandleFaint;
        owner.OnRoundEnd += HandleRoundEnd;
    }

    protected override void OnRelease(InGamePlayer owner)
    {
        owner.OnFaint -= HandleFaint;
        owner.OnRoundEnd -= HandleRoundEnd;
    }

    private void HandleFaint(FaintEventArgs e) => _fainted = true;

    private void HandleRoundEnd()
    {
        if (!_fainted)
            Complete();
    }
}
