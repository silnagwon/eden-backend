using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 게임 중 탈락.
/// </summary>
[MemoryPackable]
public partial class PlayerEliminatedNotification : IPacket
{
    public required uint playerId;
    public required EliminateReason reason;
}
