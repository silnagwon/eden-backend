using EdenBackend.Core.Sockets;
using EdenBackend.InGame;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 라운드 시작 시 배정된 직업. 본인에게만 보낸다. (비공개)
/// 마피아는 서로의 정체를 알기 때문에 마피아에게만 같은 라운드의 마피아 전원 Id 를 함께 보낸다.
/// </summary>
[MemoryPackable]
public partial class JobAssignedNotification : IPacket
{
    public required uint round;
    public required PlayerJob job;
    public required uint[] mafiaPlayerIds; // 본인이 마피아면 본인 포함 마피아 전원, 아니면 빈 배열
}
