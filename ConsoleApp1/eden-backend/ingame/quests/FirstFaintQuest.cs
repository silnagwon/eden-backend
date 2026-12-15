using EdenBackend.Core.Dto;

namespace EdenBackend.InGame.Quests;

/// <summary>
/// 가장 먼저 기절당한다. 첫 기절 묶음인지는 방이 판단해 FaintEventArgs.IsFirstInRound 로 넘긴다.
/// (밤에 동시에 기절하면 묶음 전원 공동 달성)
/// </summary>
public sealed class FirstFaintQuest : Quest
{
    public override QuestType Type => QuestType.FirstFaint;
    public override int BonusScore => 4;

    protected override void OnInitiate(InGamePlayer owner, IQuestContext context) => owner.OnFaint += HandleFaint;
    protected override void OnRelease(InGamePlayer owner) => owner.OnFaint -= HandleFaint;

    private void HandleFaint(FaintEventArgs e)
    {
        if (e.IsFirstInRound)
            Complete();
    }
}
