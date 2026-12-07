using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

// 서로 형태를 공유하는 것이 의도이기 때문에 의도적으로 한 파일로 모았습니다.

/// <summary>
/// <i>Ingame</i>
/// 카드를 사용하는 요청. (아침일 때)
/// </summary>
[MemoryPackable]
public partial class UseCardMorningRequest : IUseCardRequest
{
    public required uint cardInstanceId { get; set; }
    public required uint? targetPlayerId { get; set; }
    
    [MemoryPackOnDeserialized]
    private void Validate()
    {
        if (cardInstanceId == null)
        {
            throw new InvalidDataException("cardInstanceId cannot be null.");
        }
        
        var safeCardInstanceId = checked((int) cardInstanceId);
        if (safeCardInstanceId < 0)
        {
            throw new InvalidDataException("cardInstanceId cannot be less than zero.");
        }
        
        if (targetPlayerId == null)
        {
            return;
        }
        
        var safeTargetPlayerId = checked((int) targetPlayerId);
        if (safeTargetPlayerId < 0) {
            throw new InvalidDataException("targetPlayerId cannot be less than zero.");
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
    public required uint cardInstanceId { get; set; }
    public required uint? targetPlayerId { get; set; }

    [MemoryPackOnDeserialized]
    private void Validate()
    {
        if (cardInstanceId == null)
        {
            throw new InvalidDataException("cardInstanceId cannot be null.");
        }
        
        var safeCardInstanceId = checked((int) cardInstanceId);
        if (safeCardInstanceId < 0)
        {
            throw new InvalidDataException("cardInstanceId cannot be less than zero.");
        }
        
        if (targetPlayerId == null)
        {
            return;
        }
        
        var safeTargetPlayerId = checked((int) targetPlayerId);
        if (safeTargetPlayerId < 0) {
            throw new InvalidDataException("targetPlayerId cannot be less than zero.");
        }
    }
}

internal interface IUseCardRequest : IPacket
{
    public uint cardInstanceId { get; set; }
    public uint? targetPlayerId { get; set; }
}