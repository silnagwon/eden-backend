using EdenBackend.Card;
using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 아침에 카드 1장을 사용함. 전원에게 보낸다. (아침의 카드 사용은 공개) 한 요청에 여러 장이면 장마다 한 번.
/// 공격은 아직 결과가 나오지 않은 상태이며, 결과는 MorningAttackResultNotification 으로 온다.
/// </summary>
[MemoryPackable]
public partial class MorningCardUsedNotification : IPacket
{
    public required uint playerId;       // 사용한 사람
    public required CardId cardId;
    public required uint targetPlayerId; // 대상이 없는 카드(보급)는 0
    public required uint targetHp;       // 사용 직후 대상의 체력. 대상이 없으면 0
}
