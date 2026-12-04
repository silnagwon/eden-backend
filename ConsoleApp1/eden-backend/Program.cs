using EdenBackend.Core.Sockets;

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

        using var server = new SocketManager(options, registry);
        server.Start();

        var exit = new ManualResetEventSlim();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            exit.Set();
        };
        exit.Wait();

        server.Stop();
    }
}