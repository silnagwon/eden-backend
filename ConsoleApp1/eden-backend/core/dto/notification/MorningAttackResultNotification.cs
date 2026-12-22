using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 아침 공격의 결과. 대상이 방어했거나, 방어하지 않았거나, 반응 시간이 지났을 때 전원에게 보낸다.
/// </summary>
[MemoryPackable]
public partial class MorningAttackResultNotification : IPacket
{
    public required uint attackerId;
    public required uint targetPlayerId;
    public required bool blocked;  // 방어 카드로 막았는지
    public required uint targetHp; // 처리 후 대상의 체력. 0 이면 기절
}
