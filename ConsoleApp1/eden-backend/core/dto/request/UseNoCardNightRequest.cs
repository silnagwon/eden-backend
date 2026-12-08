using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

/// <summary>
/// <i>Ingame</i>
/// 카드를 사용하지 않고 넘기는 요청.
/// 별도의 추가 필드는 들어가지 않습니다.
/// </summary>
[MemoryPackable]
public partial class UseNoCardNightRequest : IPacket {}