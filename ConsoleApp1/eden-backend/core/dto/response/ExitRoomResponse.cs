using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Response;

/// <summary>
/// <i>Outgame</i>
/// 방 나가기 결과.
/// </summary>
[MemoryPackable]
public partial class ExitRoomResponse : IPacket
{
    public required Result result;
}
