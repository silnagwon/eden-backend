namespace EdenBackend.InGame.Quests;

/// <summary>
/// 서브 퀘스트 배정. 라운드 시작 시(직업 배정 후) 플레이어마다 하나씩 랜덤으로 뽑는다.
/// 같은 퀘스트를 여러 명이 받을 수 있다. 진영에 맞지 않는 퀘스트(IsAvailableFor)는 제외한다.
/// </summary>
public static class QuestPool
{
    // 약탈 2회 성공(StealSuccess)은 카드 시스템 이후 추가
    private static readonly Func<IQuest>[] SubQuests =
    [
        () => new UseAttackCardQuest(),
        () => new UseHealCardQuest(),
        () => new NoNightSubmitQuest(),
        () => new TargetFaintQuest(),
        () => new NeverFaintQuest(),
        () => new FirstFaintQuest(),
    ];

    /// <summary>플레이어에게 부여할 수 있는 서브 퀘스트 하나. 없으면 null.</summary>
    public static IQuest? DrawSubQuest(InGamePlayer player, Random random)
    {
        var candidates = SubQuests.Select(create => create())
            .Where(q => q.IsAvailableFor(player))
            .ToArray();

        return candidates.Length == 0 ? null : candidates[random.Next(candidates.Length)];
    }
}
