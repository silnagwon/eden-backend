using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

/// <summary>
/// <i>Ingame</i>
/// 턴을 종료하는 요청.
/// 별도의 추가 필드는 들어가지 않습니다.
/// </summary>
[MemoryPackable]
public partial class EndTurnRequest : IPacket {}