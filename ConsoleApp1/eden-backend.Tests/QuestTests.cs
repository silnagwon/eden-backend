using EdenBackend.Core.Dto;
using EdenBackend.InGame;
using EdenBackend.InGame.Quests;
using EdenBackend.Players;

namespace EdenBackend.Tests;

/// <summary>서브 퀘스트의 달성 조건. 방 없이 플레이어 이벤트만으로 확인한다. (ingame/quests)</summary>
public class QuestTests
{
    private sealed class Context(params InGamePlayer[] players) : IQuestContext
    {
        public List<IQuest> Completed { get; } = [];
        public IReadOnlyCollection<InGamePlayer> Players => players;
        public Random Random { get; } = new(1);
        public void Complete(IQuest quest) => Completed.Add(quest);
    }

    private readonly InGamePlayer _owner = MakePlayer(1);
    private readonly InGamePlayer _other = MakePlayer(2);
    private readonly Context _context;

    public QuestTests() => _context = new Context(_owner, _other);

    // 패킷을 보내지 않으므로 세션과 OutGame 이 필요 없다
    private static InGamePlayer MakePlayer(uint id) => new(new Player(id, null!, null!));

    private T Start<T>() where T : IQuest, new()
    {
        var quest = new T();
        _owner.AddQuest(quest, _context);
        return quest;
    }

    private static void Repeat(int count, Action action)
    {
        for (int i = 0; i < count; i++)
            action();
    }

    private void AssertCompletesAt(int goal, IQuest quest, Action action)
    {
        Repeat(goal - 1, action);
        Assert.False(quest.IsCompleted);
        Repeat(3, action); // 넘겨도 한 번만 달성한다
        Assert.True(quest.IsCompleted);
        Assert.Equal([quest], _context.Completed);
    }

    [Fact]
    public void 공격_3회() => AssertCompletesAt(3, Start<UseAttackCardQuest>(), () => _owner.RaiseAttack(_other));

    [Fact]
    public void 회복_3회() => AssertCompletesAt(3, Start<UseHealCardQuest>(), () => _owner.RaiseHeal(_owner));

    [Fact]
    public void 약탈_성공_2회() => AssertCompletesAt(2, Start<StealSuccessQuest>(), () => _owner.RaiseSteal(_other));

    [Fact]
    public void 다른_사람의_행동은_세지_않는다()
    {
        var quest = Start<UseAttackCardQuest>();
        Repeat(5, () => _other.RaiseAttack(_owner));

        Assert.False(quest.IsCompleted);
    }

    [Theory]
    [InlineData(0, true)] // 안 내는 것과 경찰 조사는 0장
    [InlineData(1, false)]
    public void 밤에_한_번도_내지_않으면_라운드가_끝날_때_달성한다(int cardCount, bool completed)
    {
        var quest = Start<NoNightSubmitQuest>();
        _owner.RaiseNightSubmit(0);
        _owner.RaiseNightSubmit(cardCount);
        Assert.False(quest.IsCompleted);

        _owner.RaiseRoundEnd();
        Assert.Equal(completed, quest.IsCompleted);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void 기절하지_않고_라운드가_끝나면_달성한다(bool faints, bool completed)
    {
        var quest = Start<NeverFaintQuest>();
        if (faints)
            _owner.RaiseFaint(isFirstInRound: true);
        Assert.False(quest.IsCompleted);

        _owner.RaiseRoundEnd();
        Assert.Equal(completed, quest.IsCompleted);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 라운드에서_가장_먼저_기절해야_달성한다(bool isFirst)
    {
        var quest = Start<FirstFaintQuest>();
        _owner.RaiseFaint(isFirst);

        Assert.Equal(isFirst, quest.IsCompleted);
    }

    [Fact]
    public void 지정된_대상이_기절하면_달성하고_본인은_대상이_되지_않는다()
    {
        var quest = Start<TargetFaintQuest>();
        Assert.Equal(_other.Id, quest.TargetPlayerId);

        _owner.RaiseFaint(true);
        Assert.False(quest.IsCompleted);
        _other.RaiseFaint(false);
        Assert.True(quest.IsCompleted);
    }

    [Fact]
    public void 해제된_퀘스트는_달성되지_않는다()
    {
        var quest = Start<TargetFaintQuest>();
        _owner.ClearQuests();
        _other.RaiseFaint(true);

        Assert.False(quest.IsCompleted);
        Assert.Empty(_context.Completed);
    }

    [Fact]
    public void 퀘스트별_점수가_기획과_같고_모두_뽑힐_수_있다()
    {
        var random = new Random(1);
        var drawn = Enumerable.Range(0, 500).Select(_ => QuestPool.DrawSubQuest(_owner, random)!)
            .DistinctBy(q => q.Type).ToDictionary(q => q.Type, q => q.BonusScore);

        Assert.Equal(new Dictionary<QuestType, int>
        {
            [QuestType.UseAttackCard] = 2,
            [QuestType.UseHealCard] = 2,
            [QuestType.NoNightSubmit] = 2,
            [QuestType.StealSuccess] = 3,
            [QuestType.TargetFaint] = 3,
            [QuestType.NeverFaint] = 3,
            [QuestType.FirstFaint] = 4,
        }, drawn);
    }
}
