using EdenBackend.InGame;

namespace EdenBackend.Tests;

public class GameWinnerJudgeTests
{
    private const int Win = GameWinnerJudge.WinScore;

    private static uint[] Find(params (uint Id, int Score, int ScoreBeforeSettle)[] players) =>
        GameWinnerJudge.FindWinners(players);

    [Fact]
    public void 기준_점수에_못_미치면_우승자가_없다() =>
        Assert.Empty(Find((1, Win - 1, 10), (2, 3, 3)));

    [Fact]
    public void 기준_점수에_딱_도달해도_우승한다() =>
        Assert.Equal([1u], Find((1, Win, 13), (2, Win - 1, 14)));

    [Fact]
    public void 여러_명이_넘으면_최고점이_우승한다() =>
        Assert.Equal([2u], Find((1, Win, 14), (2, Win + 2, 10)));

    [Fact]
    public void 최고점_동점이면_정산_전_점수가_높은_사람이_우승한다() =>
        Assert.Equal([2u], Find((1, Win + 1, 11), (2, Win + 1, 14), (3, Win, 15)));

    [Fact]
    public void 정산_전_점수까지_같으면_공동_우승이다() =>
        Assert.Equal([1u, 2u], Find((1, Win, 12), (2, Win, 12), (3, 0, 0)));
}
