using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

/// <summary>
/// <i>Ingame</i>
/// 동기화에 대한 요청.
/// </summary>
[MemoryPackable]
public partial class SynchronizeStateRequest : IPacket
{
    public required uint lastStateVersion;

    // [MemoryPackOnDeserialized]
    // private void Validate() {}
}