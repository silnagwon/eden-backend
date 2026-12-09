using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

/// <summary>
/// <i>Outgame</i>
/// 대기실에서 준비 상태를 바꾸는 요청. (방장 제외)
/// </summary>
[MemoryPackable]
public partial class ReadyRequest : IPacket
{
    public required bool isReady;

    // [MemoryPackOnDeserialized]
    // private void Validate() {}
}
