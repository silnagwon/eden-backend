using System.Security.Cryptography;
using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Core.Dto.Response;
using EdenBackend.Core.Sockets;
using EdenBackend.OutGame;

namespace EdenBackend.Players;

/// <summary>
/// 소켓 이벤트 → 플레이어 계층 연결부. 소켓 콜백은 단일 소비자에서 호출되며, 만료 작업과 티켓 변경만 잠금으로 직렬화한다.
/// </summary>
public sealed class PlayerNetHandler : INetEventHandler
{
    private readonly OutGameWorld _outGame;
    private readonly Dictionary<string, Player> _tickets = new();
    internal int GraceMs { get; init; } = 30_000;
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
        if (session.UserData is not Player player) return;
        bool first = !player.ReceivedPacket;
        player.ReceivedPacket = true;
        if (packet is ResumeSessionRequest request)
        {
            if (first && target == PacketTarget.OutGame && OpenSession(session, player, request.ticket)) return;
            session.Send(new ResumeSessionResponse { result = Result.InvalidState });
            return;
        }
        player.OnPacket(target, packet);
    }

    public void OnDisconnected(Session session)
    {
        if (session.UserData is not Player player) return;
        if (player.ResumeKey == null)
        {
            _outGame.Post(new OutGameEvent.PlayerDisconnected(player));
            return;
        }

        lock (_tickets) player.ResumeDeadline = Environment.TickCount64 + GraceMs;
        _ = ExpireAsync(player, session);
    }

    private bool OpenSession(Session session, Player fresh, byte[]? ticket)
    {
        Player owner = fresh;
        if (ticket == null)
        {
            ticket = RandomNumberGenerator.GetBytes(32);
            fresh.ResumeKey = Convert.ToHexString(ticket);
            lock (_tickets) _tickets.Add(fresh.ResumeKey, fresh);
        }
        else
        {
            if (ticket.Length != 32) return false;
            lock (_tickets)
            {
                if (!_tickets.TryGetValue(Convert.ToHexString(ticket), out var saved) ||
                    saved.ResumeDeadline is long end && Environment.TickCount64 >= end) return false;
                owner = saved;
                owner.ResumeDeadline = null;
                // 클라이언트가 먼저 단절을 감지한 경우에도 이전 소켓의 늦은 이벤트는 무시한다.
                var old = owner.Session;
                old.UserData = null;
                old.Close("session resumed");
                owner.Rebind(session);
                session.UserData = owner;
            }
            _outGame.Post(new OutGameEvent.PlayerDisconnected(fresh));
        }
        _outGame.Post(new OutGameEvent.SessionOpened(owner, session, ticket));
        return true;
    }

    private async Task ExpireAsync(Player player, Session disconnected)
    {
        await Task.Delay(GraceMs).ConfigureAwait(false);
        lock (_tickets)
        {
            // 복귀 후 다시 끊겼다면 새 소켓의 유예 시간을 존중한다.
            if (player.Session != disconnected || !_tickets.Remove(player.ResumeKey!)) return;
        }
        _outGame.Post(new OutGameEvent.PlayerDisconnected(player));
    }
}
