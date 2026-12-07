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
        if (useDefense && cardInstanceId == null)
        {
            throw new InvalidDataException("The useDefense should be required cardInstanceId.");
        }
    }
}