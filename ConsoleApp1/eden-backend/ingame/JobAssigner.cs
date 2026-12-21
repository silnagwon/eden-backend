namespace EdenBackend.InGame;

/// <summary>
/// 라운드 시작 시 직업 배정. 상태가 없는 순수 함수라 방 액터 밖에서도 테스트할 수 있다.
///
///   참가자를 무작위로 섞은 뒤 앞에서부터 마피아 → 경찰 → 의사 수만큼 배정하고, 나머지는 시민.
///   직업은 라운드마다 새로 뽑는다. (지난 라운드 직업과 무관)
///
///   게임 중 퇴장으로 인원이 특수 직업 수보다 적어지면 마피아 → 경찰 → 의사 순으로 채울 수 있는 만큼만 배정한다. [임시]
///   (게임 시작 시에는 Room.Lobby 에서 특수 직업 합 &lt;= 참가자 수를 확인하므로 이 경우는 퇴장 때만 생긴다)
/// </summary>
public static class JobAssigner
{
    /// <summary>플레이어 Id → 직업. playerIds 의 모든 Id 가 정확히 하나의 직업을 받는다.</summary>
    public static Dictionary<uint, PlayerJob> Assign(
        IReadOnlyCollection<uint> playerIds, int mafiaCount, int policeCount, int doctorCount, Random random)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(mafiaCount);
        ArgumentOutOfRangeException.ThrowIfNegative(policeCount);
        ArgumentOutOfRangeException.ThrowIfNegative(doctorCount);

        var shuffled = playerIds.ToArray();
        random.Shuffle(shuffled);

        var jobs = new Dictionary<uint, PlayerJob>(shuffled.Length);
        int next = 0;
        Fill(PlayerJob.MAFIA, mafiaCount);
        Fill(PlayerJob.POLICE, policeCount);
        Fill(PlayerJob.DOCTOR, doctorCount);
        Fill(PlayerJob.CITIZEN, shuffled.Length);
        return jobs;

        void Fill(PlayerJob job, int count)
        {
            for (int i = 0; i < count && next < shuffled.Length; i++)
                jobs[shuffled[next++]] = job;
        }
    }
}
