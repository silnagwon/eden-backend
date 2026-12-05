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
}