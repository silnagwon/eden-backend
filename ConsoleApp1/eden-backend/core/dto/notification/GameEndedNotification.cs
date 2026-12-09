using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 게임 종료.
/// </summary>
[MemoryPackable]
public partial class GameEndedNotification : IPacket
{
    public required uint roomId;
}
// TODO: 승패 판정 결과 (승리 진영, 점수 등)
