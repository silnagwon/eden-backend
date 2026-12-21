using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 아침 턴 시작. 전원에게 보낸다. (턴 순서는 공개)
/// 턴 플레이어에게는 이어서 드로우한 손패(HandUpdatedNotification)가 따로 간다.
/// </summary>
[MemoryPackable]
public partial class TurnStartedNotification : IPacket
{
    public required uint playerId;         // 턴 플레이어
    public required uint timeLimitSeconds; // 턴 제한 시간 (초)
}
