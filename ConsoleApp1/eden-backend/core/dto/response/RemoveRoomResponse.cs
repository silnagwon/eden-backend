using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Response;

/// <summary>
/// <i>Outgame</i>
/// 방 제거 결과.
/// </summary>
[MemoryPackable]
public partial class RemoveRoomResponse : IPacket
{
    public required Result result;
}
