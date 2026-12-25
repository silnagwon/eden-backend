using EdenBackend.InGame;

namespace EdenBackend.Tests;

public class JobAssignerTests
{
    private static uint[] Ids(int count) => Enumerable.Range(1, count).Select(i => (uint)i).ToArray();

    private static int Count(Dictionary<uint, PlayerJob> jobs, PlayerJob job) => jobs.Values.Count(j => j == job);

    [Fact]
    public void 정한_수만큼_배정하고_나머지는_시민이다()
    {
        var jobs = JobAssigner.Assign(Ids(8), mafiaCount: 2, policeCount: 1, doctorCount: 1, new Random(1));

        Assert.Equal(Ids(8), jobs.Keys.Order());
        Assert.Equal(2, Count(jobs, PlayerJob.MAFIA));
        Assert.Equal(1, Count(jobs, PlayerJob.POLICE));
        Assert.Equal(1, Count(jobs, PlayerJob.DOCTOR));
        Assert.Equal(4, Count(jobs, PlayerJob.CITIZEN));
    }

    [Fact]
    public void 인원이_모자라면_마피아_경찰_의사_순으로_채운다()
    {
        var jobs = JobAssigner.Assign(Ids(3), mafiaCount: 2, policeCount: 1, doctorCount: 1, new Random(1));

        Assert.Equal(2, Count(jobs, PlayerJob.MAFIA));
        Assert.Equal(1, Count(jobs, PlayerJob.POLICE));
        Assert.Equal(0, Count(jobs, PlayerJob.DOCTOR));
    }

    [Fact]
    public void 누구나_마피아가_될_수_있다()
    {
        var random = new Random(1);
        var mafias = Enumerable.Range(0, 200)
            .Select(_ => JobAssigner.Assign(Ids(6), 1, 1, 1, random).Single(j => j.Value == PlayerJob.MAFIA).Key);

        Assert.Equal(Ids(6), mafias.Distinct().Order());
    }

    [Fact]
    public void 직업_수가_음수면_예외를_던진다() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => JobAssigner.Assign(Ids(6), -1, 0, 0, new Random(1)));
}
