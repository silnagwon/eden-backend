using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 채팅을 게임 참가자 전체에 전달한다.
/// </summary>
[MemoryPackable]
public partial class ChatNotification : IPacket
{
    public required uint playerId;
    public required string nickname;
    public required string message;
}
