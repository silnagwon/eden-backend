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
    // 고를 수 있는 가장 큰 번호. 클라가 가진 에셋 개수와 맞춘다.
    public const uint MaxColorId = 12;
    public const uint MaxFaceId = 12;
    public const uint MaxHatId = 12;

    public required uint colorId; // 목도리 색. 현재는 1~12의 범위만 받습니다.
    public required uint faceId; // 현재는 1~12의 범위만 받습니다.
    public required uint hatId; // 0은 모자 없음. 현재는 0~12의 범위만 받습니다.

    [MemoryPackOnDeserialized]
    private void Validate()
    {
        if (colorId == 0 || colorId > MaxColorId)
        {
            throw new InvalidDataException($"colorId must be between 1 and {MaxColorId}.");
        }
        
        if (faceId == 0 || faceId > MaxFaceId)
        {
            throw new InvalidDataException($"faceId must be between 1 and {MaxFaceId}.");
        }

        if (hatId > MaxHatId)
        {
            throw new InvalidDataException($"hatId must be between 0 and {MaxHatId}.");
        }
    }
}