using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

/// <summary>
/// <i>Ingame</i>
/// 막을 수 있음을 알리는 안내입니다.
/// </summary>
[MemoryPackable]
public partial class AttackGuardGuideNotification : IPacket {}