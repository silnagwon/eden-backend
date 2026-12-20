using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 라운드 종료 결과. 전원에게 보낸다. 라운드 승리 팀 + 서브 퀘스트 달성 내역 공개 + 점수 적용 후 누적 점수.
/// </summary>
[MemoryPackable]
public partial class RoundResultNotification : IPacket
{
    public required Team winnerTeam;      // 메인퀘 승리 팀 (전원 +2 적용됨)
    public required QuestResult[] quests; // 달성한 퀘스트만
    public required PlayerScore[] scores;
}

[MemoryPackable]
public partial class QuestResult
{
    public required uint playerId;
    public required QuestType questType;
    public required uint bonusScore;
}

[MemoryPackable]
public partial class PlayerScore
{
    public required uint playerId;
    public required uint score;
}
