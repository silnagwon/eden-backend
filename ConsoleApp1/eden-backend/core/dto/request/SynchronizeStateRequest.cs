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

    [MemoryPackOnDeserialized]
    private void Validate()
    {
        if (lastStateVersion == null)
        {
            throw new InvalidDataException("lastStateVersion cannot be null.");
        }
        
        var safeLastStateVersion = checked((int) lastStateVersion);
        if (safeLastStateVersion < 0)
        {
            throw new InvalidDataException("lastStateVersion cannot be less than zero.");
        }
    }
}