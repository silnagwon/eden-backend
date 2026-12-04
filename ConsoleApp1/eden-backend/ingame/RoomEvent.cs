using EdenBackend.Core.Dto;
using EdenBackend.Core.Sockets;
using EdenBackend.Players;

namespace EdenBackend.InGame;

/// <summary>방 이벤트 큐(액터 메일박스) 항목.</summary>
public abstract record RoomEvent
{
    private RoomEvent() { }

    /// <summary>OutGame → 방: 게임 시작. Players 는 시작 시점 멤버 스냅샷(입장 순서).</summary>
    public sealed record StartGame(IReadOnlyList<Player> Players) : RoomEvent;

    /// <summary>OutGame → 방: 게임 중 플레이어가 방을 떠남 (퇴장 / 접속 종료) → 탈락 처리.</summary>
    public sealed record PlayerLeft(Player Player, EliminateReason Reason) : RoomEvent;

    /// <summary>플레이어 → 방: target = InGame 패킷 수신.</summary>
    public sealed record PlayerPacket(Player Player, IPacket Packet) : RoomEvent;
}
