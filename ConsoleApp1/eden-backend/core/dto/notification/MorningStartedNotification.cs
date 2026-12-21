using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 아침 시작. 전원에게 보낸다. 이어서 첫 턴의 TurnStartedNotification 이 온다.
/// </summary>
[MemoryPackable]
public partial class MorningStartedNotification : IPacket
{
    public required uint round;
    public required uint cycle; // 라운드 안의 아침-밤 사이클 (1 ~ 3). 아침에서 1 늘어난다
    // 이번 아침 턴 순서. 아침 시작 시점에 턴을 받을 수 있는 사람(기절자 제외)만 담는다.
    // 아침 도중 기절한 사람은 차례가 와도 건너뛰므로, 실제 턴은 TurnStartedNotification 을 기준으로 한다.
    public required uint[] turnOrder;
}
