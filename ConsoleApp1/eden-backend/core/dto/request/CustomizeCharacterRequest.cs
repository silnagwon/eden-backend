using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

/// <summary>
/// <i>Outgame</i>
/// 캐릭터를 커스터마이징하는 요청.
/// </summary>
[MemoryPackable]
public partial class CustomizeCharacterRoomRequest : IPacket
{
    public required uint colorId; // 현재는 1~12의 범위만 받습니다.
    public required uint faceId; // 현재는 1~12의 범위만 받습니다.

    [MemoryPackOnDeserialized]
    private void Validate()
    {
        if (colorId == null)
        {
            throw new InvalidDataException("colorId cannot be null.");
        }
        
        if (faceId == null)
        {
            throw new InvalidDataException("faceId cannot be null.");
        }
        
        var safeColorId = checked((int) colorId);
        if (safeColorId < 1 || safeColorId > 12)
        {
            throw new InvalidDataException("colorId must be between 1 and 12.");
        }

        var safeFaceId = checked((int) faceId);
        if (safeFaceId < 1 || safeFaceId > 12)
        {
            throw new InvalidDataException("faceId must be between 1 and 12.");
        }
    }
}