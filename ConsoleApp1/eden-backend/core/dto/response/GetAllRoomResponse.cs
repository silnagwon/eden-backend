using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Response;

/// <summary>
/// <i>Outgame</i>
/// 방 목록 전체 조회 결과.
/// 패킷 크기 제한 때문에 여러 개로 나눠 보내며, isLast == true 인 패킷까지 이어 붙이면 전체 목록이다.
/// 방이 없으면 빈 목록 1개(isLast = true)를 보낸다.
/// </summary>
[MemoryPackable]
public partial class GetAllRoomResponse : IPacket
{
    public required RoomSummary[] rooms;
    public required bool isLast;
}

// 다른 usage 가 없으므로 이쪽에 배치합니다.
[MemoryPackable]
public partial class RoomSummary
{
    public required uint roomId;
    public required string roomName;
    public required string ownerNickname;
    public required uint memberCount;
    public required uint maxPlayers;
    public required bool hasPassword;
    public required bool isPlaying;
}
