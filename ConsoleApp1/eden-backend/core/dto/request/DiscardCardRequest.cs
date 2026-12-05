using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

/// <summary>
/// <i>Ingame</i>
/// 초과된 카드를 버리는 요청.
/// </summary>
[MemoryPackable]
public partial class DiscardCardRequest : IPacket
{
    public required uint[] cardInstanceIds;
}