using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 게임 종료. 우승자와 최종 누적 점수를 공개한다.
/// </summary>
[MemoryPackable]
public partial class GameEndedNotification : IPacket
{
    public required uint roomId;
    public required uint[] winnerIds;     // 우승자. 보통 1명, 끝까지 동점이면 여러 명. 퇴장으로 끝나 우승자가 없으면 빈 배열
    public required PlayerScore[] scores; // 최종 누적 점수 (게임에 남은 플레이어)
}
