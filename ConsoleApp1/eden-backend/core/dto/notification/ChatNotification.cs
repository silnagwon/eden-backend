using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 채팅을 전달한다. 받는 사람은 채널에 따라 다르다. (<see cref="ChatChannel" /> 참고)
/// </summary>
[MemoryPackable]
public partial class ChatNotification : IPacket
{
    public required ChatChannel channel;
    public required uint playerId;
    public required string nickname;
    public required string message;
}
