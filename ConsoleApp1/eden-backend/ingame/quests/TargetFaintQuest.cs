using EdenBackend.Core.Dto;

namespace EdenBackend.InGame.Quests;

/// <summary>
/// 특정 플레이어(랜덤, 본인 제외)가 기절한다.
/// 대상이 라운드 중 나가면 대상의 InGamePlayer 가 버려지므로 달성할 수 없다. (실패)
/// </summary>
public sealed class TargetFaintQuest : Quest
{
    private InGamePlayer? _target;

    public override QuestType Type => QuestType.TargetFaint;
    public override int BonusScore => 3;
    public override uint TargetPlayerId => _target?.Id ?? 0;

    protected override void OnInitiate(InGamePlayer owner, IQuestContext context)
    {
        var candidates = context.Players.Where(p => p != owner).ToArray();
        if (candidates.Length == 0)
            return; // 대상이 없으면 달성 불가

        _target = candidates[context.Random.Next(candidates.Length)];
        _target.OnFaint += HandleTargetFaint;
    }

    protected override void OnRelease(InGamePlayer owner)
    {
        if (_target != null)
            _target.OnFaint -= HandleTargetFaint;
    }

    private void HandleTargetFaint(FaintEventArgs e) => Complete();
}
