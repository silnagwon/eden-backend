using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

// 서로 형태를 공유하는 것이 의도이기 때문에 의도적으로 한 파일로 모았습니다.

/// <summary>
/// <i>Ingame</i>
/// 카드를 사용하는 요청. (아침일 때)
/// 카드를 써도 턴은 끝나지 않는다. 자기 턴 동안 여러 번 보낼 수 있고, 턴을 끝내려면 EndTurnRequest 를 보낸다.
/// 공격 카드는 턴마다 1장까지만 쓸 수 있다.
/// </summary>
[MemoryPackable]
public partial class UseCardMorningRequest : IUseCardRequest
{
    public required CardData[] cardDatas { get; set; }

    [MemoryPackOnDeserialized]
    private void Validate()
    {
        if (cardDatas == null)
        {
            throw new InvalidDataException("The cardDatas cannot be null.");
        }
    }
}

/// <summary>
/// <i>Ingame</i>
/// 카드를 사용하는 요청. (밤일 때)
/// </summary>
[MemoryPackable]
public partial class UseCardNightRequest : IUseCardRequest
{
    public required CardData[] cardDatas { get; set; }

    [MemoryPackOnDeserialized]
    private void Validate()
    {
        if (cardDatas == null)
        {
            throw new InvalidDataException("The cardDatas cannot be null.");
        }
    }
}

internal interface IUseCardRequest : IPacket
{
    public CardData[] cardDatas { get; set; }
}

/// <<summary>
/// 카드에 대한 요청 데이터.
/// </summary>
[MemoryPackable]
public partial class CardData
{
    public required uint cardInstanceId { get; set; }
    public required uint targetPlayerId { get; set; } // 대상이 없는 카드(방어, 보급)는 0

    // [MemoryPackOnDeserialized]
    // private void Validate() {}
}