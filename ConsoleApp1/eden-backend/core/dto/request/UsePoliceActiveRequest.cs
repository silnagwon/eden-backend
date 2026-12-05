using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

/// <summary>
/// <i>Ingame</i>
/// 경찰 능력 사용에 대한 요청.
/// </summary>
[MemoryPackable]
public partial class UsePoliceActiveRequest : IPacket
{
    public required uint discardCardInstanceId; // 이름 보류
    public required uint targetPlayerId;

    [MemoryPackOnDeserialized]
    private void Validate()
    {
        if (discardCardInstanceId == null)
        {
            throw new InvalidDataException("discardCardInstanceId cannot be null.");
        }
        
        var safeDiscardCardInstanceId = checked((int) discardCardInstanceId);
        if (safeDiscardCardInstanceId < 0)
        {
            throw new InvalidDataException("discardCardInstanceId cannot be less than zero.");
        }
        
        if (targetPlayerId == null)
        {
            throw new InvalidDataException("targetPlayerId cannot be null.");
        }
        
        var safeTargetPlayerId = checked((int) targetPlayerId);
        if (safeTargetPlayerId < 0) {
            throw new InvalidDataException("targetPlayerId cannot be less than zero.");
        }
    }
}