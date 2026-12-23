using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

/// <summary>
/// <i>Ingame</i>
/// 현재 상태를 다시 받는 요청. SynchronizeStateResponse 로 답한다.
/// </summary>
[MemoryPackable]
public partial class SynchronizeStateRequest : IPacket
{
    public required uint lastStateVersion; // 아직 쓰지 않는다. 값과 무관하게 항상 전체 상태를 보낸다

    // [MemoryPackOnDeserialized]
    // private void Validate() {}
}