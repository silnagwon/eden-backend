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
    public string? password;

    // [MemoryPackOnDeserialized]
    // private void Validate() {}
}