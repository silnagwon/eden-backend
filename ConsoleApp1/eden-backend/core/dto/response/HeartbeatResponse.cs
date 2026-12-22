using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Response;

/// <summary>
/// <i>Outgame</i>
/// 하트비트 응답. HeartbeatRequest 를 보낸 클라에게만 간다.
/// 한동안 오지 않으면 클라 쪽에서도 서버와의 연결이 끊긴 것으로 볼 수 있다.
/// </summary>
[MemoryPackable]
public partial class HeartbeatResponse : IPacket {}
