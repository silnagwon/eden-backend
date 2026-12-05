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

    [MemoryPackOnDeserialized]
    private void Validate()
    {
        // roomName
        if (string.IsNullOrWhiteSpace(roomName))
        {
            throw new InvalidDataException("the roomName cannot be null or empty.");
        }

        // maxPlayers
        if (maxPlayers == null)
        {
            throw new InvalidDataException("the maxPlayers cannot be null.");
        }

        var safeMaxPlayers = checked((int) maxPlayers);
        // 이는 임시입니다.
        if (safeMaxPlayers <= 0)
        {
            throw new InvalidDataException("the maxPlayers cannot be less or equal to zero.");
        }

        // 이는 임시입니다.
        if (safeMaxPlayers > 12)
        {
            throw new InvalidDataException("the maxPlayers cannot be more than 12.");
        }

        // specialRole
        if (specialRole == null)
        {
            throw new InvalidDataException("the specialRole cannot be null.");
        }

        if (specialRole.doctorCount == null || specialRole.mafiaCount == null || specialRole.policeCount == null)
        {
            throw new InvalidDataException("the specialRole counts cannot be empty.");
        }
        
        var safeDoctorCount = checked((int) specialRole.doctorCount);
        var safeMafiaCount = checked((int)specialRole.mafiaCount);
        var safePoliceCount = checked((int)specialRole.policeCount);
        if (safeDoctorCount < 0 || safeMafiaCount < 0 || safePoliceCount < 0)
        {
            throw new InvalidDataException("the specialRole count cannot be less than zero.");
        }
        
        var countSum = specialRole.doctorCount + specialRole.mafiaCount + specialRole.policeCount;
        // 이 부분은 명확히 정해지지 않았기에 임시로 정하였습니다.
        if (countSum > maxPlayers)
        {
            throw new InvalidDataException("the maxPlayers cannot be more than maxPlayers.");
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