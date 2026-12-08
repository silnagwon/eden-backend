using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Response;

/// <summary>
/// <i>Outgame</i>
/// 게임 시작 결과.
/// </summary>
[MemoryPackable]
public partial class StartGameResponse : IPacket
{
    public required Result result;
}
