using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 서브 퀘스트 달성. 달성한 본인에게만 즉시 보낸다. 점수는 라운드 종료 시 적용된다.
/// </summary>
[MemoryPackable]
public partial class QuestCompletedNotification : IPacket
{
    public required QuestType questType;
    public required uint bonusScore;
}
