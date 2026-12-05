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

    [MemoryPackOnDeserialized]
    private void Validate()
    {
        if (cardInstanceIds == null)
        {
            throw new InvalidDataException("cardInstanceIds cannot be null.");
        }

        foreach (var cardInstanceId in cardInstanceIds)
        {
            if (cardInstanceId == null)
            {
                throw new InvalidDataException("cardInstanceId cannot be null.");
            }
            
            var safeCardInstanceId = checked((int) cardInstanceId);
            if (safeCardInstanceId < 0)
            {
                throw new InvalidDataException("cardInstanceId cannot be less than zero.");
            }
        }
    }
}