using EdenBackend.Core.Dto;

namespace EdenBackend.InGame;

/// <summary>
/// 라운드 승패 판정 (메인 퀘스트). 상태가 없는 순수 함수라 방 액터 밖에서도 테스트할 수 있다.
///
///   라운드 종료 시 "서 있는" 마피아 수 >= 서 있는 시민 팀 수 → 마피아 승, 아니면 시민 승
///   서 있음 = 기절하지 않음 (Hp > 0). 퇴장한 플레이어는 넘기지 않는다.
///   직업이 없는 플레이어(배정 전)는 어느 쪽에도 세지 않는다.
/// </summary>
public static class RoundJudge
{
    /// <summary>라운드 승리 팀 전원에게 주는 점수</summary>
    public const int TeamWinBonus = 2;

    /// <summary>직업의 팀. 직업이 없으면(배정 전) null.</summary>
    public static Team? TeamOf(PlayerJob? job) => job switch
    {
        null => null,
        PlayerJob.MAFIA => Team.Mafia,
        _ => Team.Citizen,
    };

    public static Team? TeamOf(InGamePlayer player) => TeamOf(player.Job);

    /// <summary>승리 팀. 서 있는 마피아 수가 서 있는 시민 팀 수 이상이면 마피아 승.</summary>
    public static Team Judge(IEnumerable<InGamePlayer> players)
        => Judge(players.Select(p => (p.Job, IsStanding: p.Hp > 0)));

    /// <summary>판정 본체. (직업, 서 있는지) 목록만 받는다.</summary>
    public static Team Judge(IEnumerable<(PlayerJob? Job, bool IsStanding)> players)
    {
        int mafia = 0, citizen = 0;
        foreach (var (job, isStanding) in players)
        {
            if (!isStanding)
                continue;

            switch (TeamOf(job))
            {
                case Team.Mafia: mafia++; break;
                case Team.Citizen: citizen++; break;
            }
        }

        return mafia >= citizen ? Team.Mafia : Team.Citizen;
    }
}
