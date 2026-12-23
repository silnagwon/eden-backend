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
    public required uint colorId; // 목도리 색. 현재는 1~12의 범위만 받습니다.
    public required uint faceId; // 현재는 1~12의 범위만 받습니다.
    public required uint hatId; // 0은 모자 없음. 현재는 0~12의 범위만 받습니다.

    [MemoryPackOnDeserialized]
    private void Validate()
    {
        if (colorId == 0 || colorId > 12)
        {
            throw new InvalidDataException("colorId must be between 1 and 12.");
        }
        
        if (faceId == 0 || faceId > 12)
        {
            throw new InvalidDataException("faceId must be between 1 and 12.");
        }

        if (hatId > 12)
        {
            throw new InvalidDataException("hatId must be between 0 and 12.");
        }
    }
}