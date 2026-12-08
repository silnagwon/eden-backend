using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Response;

/// <summary>
/// <i>Outgame</i>
/// 캐릭터 커스터마이징 결과.
/// </summary>
[MemoryPackable]
public partial class CustomizeCharacterResponse : IPacket
{
    public required Result result;
}
