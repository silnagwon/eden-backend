using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

/// <summary>
/// <i>Outgame</i>
/// 방장이 대기실에서 다른 플레이어를 내보내는 요청.
/// </summary>
[MemoryPackable]
public partial class KickRequest : IPacket
{
    public required uint targetPlayerId;

    // [MemoryPackOnDeserialized]
    // private void Validate() {}
}
