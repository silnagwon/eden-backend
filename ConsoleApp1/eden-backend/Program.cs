using System.Runtime.InteropServices;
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

        // Ctrl+C (SIGINT): 바로 종료한다. 진행 중인 게임은 사라진다.
        var exit = new ManualResetEventSlim();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            exit.Set();
        };

        // SIGTERM (systemctl stop): 정리 모드. 새 접속은 받지 않고, 진행 중인 게임이 끝나면 종료한다.
        // 무중단 배포에서 새 버전이 뜬 뒤 옛 버전에 보낸다. (deploy/eden-deploy.sh)
        var drain = new ManualResetEventSlim();
        using var sigterm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, ctx =>
        {
            ctx.Cancel = true;
            drain.Set();
        });

        WaitHandle.WaitAny([exit.WaitHandle, drain.WaitHandle]);

        if (!exit.IsSet)
        {
            Console.WriteLine($"[Server] draining: waiting for running games to end (max {options.DrainTimeout})");
            server.StopAccepting();
            var drained = new ManualResetEventSlim();
            outGame.BeginDrain(drained.Set);

            int signaled = WaitHandle.WaitAny([drained.WaitHandle, exit.WaitHandle], options.DrainTimeout);
            Console.WriteLine(signaled switch
            {
                0 => "[Server] all games ended",
                1 => "[Server] interrupted while draining",
                _ => "[Server] drain timeout: closing remaining games",
            });
        }

        server.Stop();
        outGame.Stop();
        roomTimer.Stop();
    }
}
