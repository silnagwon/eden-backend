using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

/// <summary>
/// <i>Outgame</i>
/// 방에 참가하는 요청.
/// </summary>
[MemoryPackable]
public partial class JoinRoomRequest : IPacket
{
    public required uint roomId;

    [MemoryPackOnDeserialized]
    private void Validate()
    {
        if (roomId == null)
        {
            throw new InvalidDataException("roomId cannot be null.");
        }
        
        var safeRoomId = checked((int) roomId);
        if (safeRoomId < 0)
        {
            throw new InvalidDataException("roomId cannot be less than zero.");
        }
    }
}