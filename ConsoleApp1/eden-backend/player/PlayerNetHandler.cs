using EdenBackend.Core.Sockets;
using EdenBackend.OutGame;

namespace EdenBackend.Players;

/// <summary>
/// 소켓 이벤트 → 플레이어 계층 연결부. 모든 메서드는 SocketManager 스레드 하나에서만 호출된다.
/// </summary>
public sealed class PlayerNetHandler : INetEventHandler
{
    private readonly OutGameWorld _outGame;
    private uint _nextPlayerId; // SocketManager 스레드 전용이라 Interlocked 불필요

    public PlayerNetHandler(OutGameWorld outGame)
    {
        _outGame = outGame;
    }

    public void OnConnected(Session session)
    {
        var player = new Player(++_nextPlayerId, session, _outGame);
        session.UserData = player;
        _outGame.Post(new OutGameEvent.PlayerConnected(player));
    }

    public void OnReceived(Session session, PacketTarget target, IPacket packet)
    {
        if (session.UserData is Player player)
            player.OnPacket(target, packet);
    }

    public void OnDisconnected(Session session)
    {
        if (session.UserData is Player player)
            _outGame.Post(new OutGameEvent.PlayerDisconnected(player));
    }
}
