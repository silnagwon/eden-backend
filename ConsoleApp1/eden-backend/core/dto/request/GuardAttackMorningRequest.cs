using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

/// <summary>
/// <i>Ingame</i>
/// 공격을 막는 요청. (아침일 때)
/// </summary>
[MemoryPackable]
public partial class GuardAttackMorningRequest : IPacket
{
    public required bool useDefense;
    public required uint? cardInstanceId;

    [MemoryPackOnDeserialized]
    private void Validate()
    {
        if (useDefense == null)
        {
            throw new InvalidDataException("useDefense cannot be null.");
        }

        if (cardInstanceId == null)
        {
            return;
        }
        
        var safeCardInstanceId = checked((int) cardInstanceId);
        if (safeCardInstanceId < 0)
        {
            throw new InvalidDataException("cardInstanceId cannot be less than zero.");
        }
    }
}