using EdenBackend.Core.Dto;
using EdenBackend.InGame;

namespace EdenBackend.Tests;

public class RoundJudgeTests
{
    private static Team Judge(params (PlayerJob? Job, bool IsStanding)[] players) => RoundJudge.Judge(players);

    [Theory]
    [InlineData(1, 2, Team.Citizen)]
    [InlineData(2, 2, Team.Mafia)] // 같은 수면 마피아 승
    [InlineData(2, 1, Team.Mafia)]
    [InlineData(0, 1, Team.Citizen)]
    public void 서_있는_마피아가_시민_팀_이상이면_마피아가_이긴다(int mafia, int citizen, Team expected)
    {
        var players = Enumerable.Repeat(((PlayerJob?)PlayerJob.MAFIA, true), mafia)
            .Concat(Enumerable.Repeat(((PlayerJob?)PlayerJob.CITIZEN, true), citizen));

        Assert.Equal(expected, RoundJudge.Judge(players));
    }

    [Fact]
    public void 기절한_사람은_세지_않는다() =>
        Assert.Equal(Team.Citizen, Judge(
            (PlayerJob.MAFIA, false), (PlayerJob.MAFIA, true),
            (PlayerJob.CITIZEN, true), (PlayerJob.CITIZEN, true)));

    [Fact]
    public void 의사와_경찰은_시민_팀이다() =>
        Assert.Equal(Team.Citizen, Judge(
            (PlayerJob.MAFIA, true), (PlayerJob.DOCTOR, true), (PlayerJob.POLICE, true)));

    [Fact]
    public void 직업이_없으면_어느_팀에도_세지_않는다() =>
        Assert.Equal(Team.Mafia, Judge((PlayerJob.MAFIA, true), (PlayerJob.CITIZEN, true), (null, true)));
}
