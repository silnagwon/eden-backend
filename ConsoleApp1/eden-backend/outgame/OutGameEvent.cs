using EdenBackend.Core.Sockets;
using EdenBackend.InGame;
using EdenBackend.Players;

namespace EdenBackend.OutGame;

/// <summary>OutGame 이벤트 큐 항목.</summary>
public abstract record OutGameEvent
{
    private OutGameEvent() { }

    /// <summary>소켓 접속. (아직 초기화 완료 전)</summary>
    public sealed record PlayerConnected(Player Player) : OutGameEvent;

    /// <summary>소켓 종료. 이 플레이어의 마지막 이벤트.</summary>
    public sealed record PlayerDisconnected(Player Player) : OutGameEvent;

    /// <summary>target = OutGame 패킷 수신.</summary>
    public sealed record PlayerPacket(Player Player, IPacket Packet) : OutGameEvent;

    /// <summary>방 액터 → OutGame: 게임이 끝났음.</summary>
    public sealed record GameEnded(Room Room) : OutGameEvent;
}
