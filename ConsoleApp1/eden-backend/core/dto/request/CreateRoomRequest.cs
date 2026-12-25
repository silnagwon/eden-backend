using EdenBackend.Core.Sockets;
using EdenBackend.InGame;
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
    public string? password; // null 또는 빈 문자열이면 공개방

    [MemoryPackOnDeserialized]
    private void Validate()
    {
        // roomName
        if (string.IsNullOrWhiteSpace(roomName))
        {
            throw new InvalidDataException("the roomName cannot be null or empty.");
        }

        // maxPlayers
        // 이는 임시입니다.
        if (maxPlayers > Room.MaxPlayersLimit)
        {
            throw new InvalidDataException($"the maxPlayers cannot be more than {Room.MaxPlayersLimit}.");
        }

        // specialRole
        if (specialRole == null)
        {
            throw new InvalidDataException("the specialRole cannot be null.");
        }
        
        // uint 끼리 더하면 합이 넘쳐 작은 값으로 통과할 수 있으므로 ulong 으로 더한다.
        ulong countSum = (ulong)specialRole.doctorCount + specialRole.mafiaCount + specialRole.policeCount;
        // 이 부분은 명확히 정해지지 않았기에 임시로 정하였습니다.
        if (countSum > maxPlayers)
        {
            throw new InvalidDataException("the sum of specialRole counts cannot be more than maxPlayers.");
        }
    }
}

// 현재는 분리하기에 그리 크지 않으며 다른 usage가 없기 때문에 이쪽에 배치합니다.
[MemoryPackable]
public partial record SpecialRole
{
    public required uint mafiaCount;
    public required uint policeCount;
    public required uint doctorCount;
};