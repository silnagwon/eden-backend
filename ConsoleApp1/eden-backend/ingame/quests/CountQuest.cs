namespace EdenBackend.InGame.Quests;

/// <summary>
/// 같은 행동을 Goal 번 하면 달성하는 퀘스트의 공통 처리.
/// 하위 클래스는 셀 이벤트를 구독하고, 이벤트마다 CountUp 을 호출한다.
/// </summary>
public abstract class CountQuest : Quest
{
    private int _count;

    /// <summary>달성에 필요한 횟수.</summary>
    protected abstract int Goal { get; }

    protected void CountUp()
    {
        if (++_count >= Goal)
            Complete();
    }
}
