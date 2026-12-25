using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Response;

// 최초 접속에는 null, 재접속에는 해당 플레이어에게만 발급한 32바이트 티켓을 사용한다.
[MemoryPackable]
public partial class ResumeSessionResponse : IPacket
{
    public Result result;
    public uint playerId;
    public uint roomId;
    public byte[]? ticket;
}
