namespace EdenBackend.InGame;

/// <summary>
/// 게임 우승 판정. 라운드 정산이 끝난 뒤 호출한다. 상태가 없는 순수 함수라 방 액터 밖에서도 테스트할 수 있다.
///
///   정산 후 점수가 WinScore 이상인 플레이어 중 최고점이 우승
///   최고점 동점이면 정산 전 점수가 높은 사람이 우승
///   그래도 동점이면 공동 우승 (기획 미정)
///   WinScore 이상이 없으면 우승자 없음 → 다음 라운드
/// </summary>
public static class GameWinnerJudge
{
    /// <summary>우승 기준 점수 [초안]</summary>
    public const int WinScore = 15;

    /// <summary>우승자 Id. 없으면 빈 배열 (게임 계속).</summary>
    public static uint[] FindWinners(IEnumerable<(uint Id, int Score, int ScoreBeforeSettle)> players)
    {
        var candidates = players.Where(p => p.Score >= WinScore).ToArray();
        if (candidates.Length == 0)
            return [];

        int best = candidates.Max(p => p.Score);
        var top = candidates.Where(p => p.Score == best).ToArray();

        int bestBefore = top.Max(p => p.ScoreBeforeSettle);
        return top.Where(p => p.ScoreBeforeSettle == bestBefore)
            .Select(p => p.Id)
            .ToArray();
    }
}
