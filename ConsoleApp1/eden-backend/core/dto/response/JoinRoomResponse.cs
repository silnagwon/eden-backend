using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Response;

/// <summary>
/// <i>Outgame</i>
/// 방 참가 결과.
/// </summary>
[MemoryPackable]
public partial class JoinRoomResponse : IPacket
{
    public required Result result;
    public required uint roomId;
}
