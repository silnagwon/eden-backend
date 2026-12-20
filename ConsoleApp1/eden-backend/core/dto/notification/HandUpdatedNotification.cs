using EdenBackend.Card;
using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 손패가 바뀔 때마다(지급, 드로우, 버리기) 본인에게만 보내는 손패 전체 목록. (비공개)
/// </summary>
[MemoryPackable]
public partial class HandUpdatedNotification : IPacket
{
    public required HandCard[] cards;
}

/// <summary>손패의 카드 한 장. 카드를 쓰거나 버릴 때 cardInstanceId 로 지정한다.</summary>
[MemoryPackable]
public partial class HandCard
{
    public required uint cardInstanceId;
    public required CardId cardId;
}
