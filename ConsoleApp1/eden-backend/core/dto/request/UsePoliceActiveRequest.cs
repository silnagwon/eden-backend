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

    // [MemoryPackOnDeserialized]
    // private void Validate() {}
}