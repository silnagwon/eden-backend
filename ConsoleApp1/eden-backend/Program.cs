using EdenBackend.Core.Sockets;
using EdenBackend.InGame.Utils;
using EdenBackend.OutGame;
using EdenBackend.Players;

namespace ConsoleApp1;

static class Program
{
    static void Main(string[] args)
    {
        var registry = new PacketRegistry();
        registry.Init();
        var options = new ServerOptions
        {
            Port = 7777,
            MaxSessions = 30_000,
        };

        using var roomTimer = new RoomTimer();
        roomTimer.Start();

        using var outGame = new OutGameWorld(roomTimer);
        outGame.Start();

        using var server = new SocketManager(options, registry, new PlayerNetHandler(outGame));
        server.Start();

        var exit = new ManualResetEventSlim();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            exit.Set();
        };
        exit.Wait();

        server.Stop();
        outGame.Stop();
        roomTimer.Stop();
    }
}