using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Outgame</i>
/// 방에서 강퇴당했음을 본인에게 알린다.
/// </summary>
[MemoryPackable]
public partial class KickedNotification : IPacket
{
    public required uint roomId;
}
