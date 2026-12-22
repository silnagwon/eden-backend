using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 경찰 조사 결과. 조사한 본인에게만 바로 보낸다. (비공개. 밤 결과에도 담지 않는다)
/// </summary>
[MemoryPackable]
public partial class PoliceResultNotification : IPacket
{
    public required uint targetPlayerId;
    public required bool isMafia;
}
