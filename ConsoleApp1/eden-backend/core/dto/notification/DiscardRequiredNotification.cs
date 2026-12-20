using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 턴을 끝내려 했지만 손패가 상한(6장)을 넘을 때 본인에게 보낸다.
/// count 장을 DiscardCardRequest 로 버리면 턴이 넘어간다. 턴 시간이 다 되면 서버가 무작위로 버린다.
/// </summary>
[MemoryPackable]
public partial class DiscardRequiredNotification : IPacket
{
    public required uint count;
}
