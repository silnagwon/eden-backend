using System.Net.Sockets;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Core.Sockets;
using EdenBackend.InGame.Utils;
using EdenBackend.OutGame;
using EdenBackend.Players;

namespace EdenBackend.Tests;

public sealed class SessionRecoveryTests : IDisposable
{
    private readonly PacketRegistry _registry = new();
    private readonly List<Socket> _sockets = [];
    private readonly OutGameWorld _world = new(new RoomTimer());
    private readonly PlayerNetHandler _handler;

    public SessionRecoveryTests()
    {
        _registry.Init();
        _handler = new PlayerNetHandler(_world) { GraceMs = 500 };
    }

    private Session Connect()
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        _sockets.Add(socket);
        var session = new Session(_sockets.Count, socket, new ServerOptions(), _registry, new PacketQueue(), _ => { });
        _handler.OnConnected(session);
        return session;
    }

    private Player Open(Session session, byte[]? ticket = null)
    {
        _handler.OnReceived(session, PacketTarget.OutGame, new ResumeSessionRequest { ticket = ticket });
        return Assert.IsType<Player>(session.UserData);
    }

    [Fact]
    public async Task OldExpiryCannotRemoveResumedPlayer()
    {
        var old = Connect();
        var player = Open(old);
        var ticket = Convert.FromHexString(player.ResumeKey!);
        old.Close();
        _handler.OnDisconnected(old);
        var current = Connect();
        Assert.Same(player, Open(current, ticket));
        int pending = _world.PendingEventCount;
        await Task.Delay(_handler.GraceMs + 200);
        Assert.Equal(pending, _world.PendingEventCount);
        Assert.Same(current, player.Session);
        Assert.Same(player, Open(Connect(), ticket));
        Assert.False(current.IsConnected);
        int beforeLateClose = _world.PendingEventCount;
        _handler.OnDisconnected(current);
        Assert.Equal(beforeLateClose, _world.PendingEventCount);
    }

    [Fact]
    public async Task MissingInvalidAndExpiredTicketsCannotRestoreIdentity()
    {
        var original = Connect();
        var player = Open(original);
        var ticket = Convert.FromHexString(player.ResumeKey!);
        Assert.NotSame(player, Open(Connect(), new byte[32]));
        Assert.NotSame(player, Open(Connect(), [1]));
        var active = Connect();
        Open(active);
        Assert.NotSame(player, Open(active, ticket));
        Assert.Same(original, player.Session);
        original.Close();
        int before = _world.PendingEventCount;
        _handler.OnDisconnected(original);
        Assert.Equal(before, _world.PendingEventCount);
        await Task.Delay(_handler.GraceMs + 200);
        Assert.Equal(before + 1, _world.PendingEventCount);
        Assert.NotSame(player, Open(Connect(), ticket));
    }

    [Fact]
    public void LegacyClientLeavesImmediately()
    {
        var legacy = Connect();
        int before = _world.PendingEventCount;
        _handler.OnDisconnected(legacy);
        Assert.Equal(before + 1, _world.PendingEventCount);
    }

    public void Dispose()
    {
        foreach (var socket in _sockets) socket.Dispose();
        _world.Dispose();
    }
}
