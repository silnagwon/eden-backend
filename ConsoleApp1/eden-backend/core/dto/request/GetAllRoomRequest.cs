using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

/// <summary>
/// <i>Outgame</i>
/// 모든 방에 대한 목록 요청.
/// 별도의 추가 필드는 들어가지 않습니다.
/// </summary>
[MemoryPackable]
public partial class GetAllRoomRequest : IPacket {}