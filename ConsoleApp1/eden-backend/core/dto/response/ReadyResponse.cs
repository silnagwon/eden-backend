using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Response;

/// <summary>
/// <i>Outgame</i>
/// 준비 상태 변경 결과.
/// </summary>
[MemoryPackable]
public partial class ReadyResponse : IPacket
{
    public required Result result;
}
