using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 게임 시작. 참가자 전원에게 보낸다.
/// </summary>
[MemoryPackable]
public partial class GameStartedNotification : IPacket
{
    public required uint roomId;
    public required uint[] playerIds;
}
