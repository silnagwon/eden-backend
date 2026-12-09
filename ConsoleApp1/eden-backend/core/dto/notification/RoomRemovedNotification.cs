using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Outgame</i>
/// 방장이 방을 제거했음을 남은 멤버에게 알린다.
/// </summary>
[MemoryPackable]
public partial class RoomRemovedNotification : IPacket
{
    public required uint roomId;
}
