using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

/// <summary>
/// <i>Outgame</i>
/// 연결이 살아 있음을 알리는 요청. 클라가 5초마다 보내고, 서버는 바로 HeartbeatResponse 로 답한다.
/// 소켓 계층(<see cref="Session" />)이 처리하므로 OutGame / 방 이벤트 큐에는 들어가지 않는다.
/// 한 번이라도 보낸 세션은 그때부터 <see cref="ServerOptions.HeartbeatTimeout" /> 의 적용을 받으므로,
/// 보내기 시작했으면 연결이 끝날 때까지 계속 보내야 한다.
/// 별도의 추가 필드는 들어가지 않습니다.
/// </summary>
[MemoryPackable]
public partial class HeartbeatRequest : IPacket {}
