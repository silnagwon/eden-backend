using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Response;

/// <summary>
/// <i>Outgame</i>
/// 강퇴 결과.
/// </summary>
[MemoryPackable]
public partial class KickResponse : IPacket
{
    public required Result result;
}
