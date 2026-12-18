using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 라운드 시작 시 부여된 서브 퀘스트. 본인에게만 보낸다. (비공개)
/// </summary>
[MemoryPackable]
public partial class QuestAssignedNotification : IPacket
{
    public required QuestType questType;
    public required uint targetPlayerId; // 대상이 있는 퀘스트(TargetFaint)만. 없으면 0
}
