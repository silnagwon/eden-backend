using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 라운드 시작. 체력을 되돌린 직후, 손패 / 직업 / 퀘스트 알림보다 먼저 전원에게 보낸다.
/// </summary>
[MemoryPackable]
public partial class RoundStartedNotification : IPacket
{
    public required uint round;     // 라운드 (1부터)
    public required PlayerHp[] hps; // 되돌린 뒤 전원의 체력 (5 - 기절 횟수, 최소 1)
}
