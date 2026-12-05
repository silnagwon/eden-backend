using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

/// <summary>
/// <i>Outgame</i>
/// 방을 생성하는 요청.
/// </summary>
[MemoryPackable]
public partial class CreateRoomRequest : IPacket
{
    public required string roomName;
    public required uint maxPlayers;
    public required SpecialRole specialRole;
}

// 현재는 분리하기에 그리 크지 않으며 다른 usage가 없기 때문에 이쪽에 배치합니다.
[MemoryPackable]
public partial record SpecialRole
{
    public required uint mafiaCount;
    public required uint policeCount;
    public required uint doctorCount;
};