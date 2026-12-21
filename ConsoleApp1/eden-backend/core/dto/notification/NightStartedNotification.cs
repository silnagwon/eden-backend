using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 밤 시작. 전원에게 보낸다. (같은 사이클의 아침이 끝난 뒤)
/// timeLimitSeconds 가 지나거나 행동할 수 있는 사람이 전원 제출하면 밤이 끝나고 아침이 시작된다.
/// </summary>
[MemoryPackable]
public partial class NightStartedNotification : IPacket
{
    public required uint round;            // 라운드 (1부터)
    public required uint cycle;            // 라운드 안의 아침-밤 사이클 (1 ~ 3)
    public required uint timeLimitSeconds; // 밤 제한 시간 (초)
}
