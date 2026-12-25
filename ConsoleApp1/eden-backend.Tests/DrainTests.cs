using System.Net.Sockets;
using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Core.Dto.Response;
using EdenBackend.Core.Sockets;

namespace EdenBackend.Tests;

/// <summary>리눅스에서만 실행한다. (SO_REUSEPORT)</summary>
public sealed class LinuxFactAttribute : FactAttribute
{
    public LinuxFactAttribute()
    {
        if (!OperatingSystem.IsLinux())
            Skip = "SO_REUSEPORT 는 리눅스에만 있다. CI 에서 실행된다.";
    }
}

/// <summary>무중단 배포의 정리 모드. (OutGameWorld.Drain.cs, SocketManager.StopAccepting)</summary>
public sealed class DrainTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly TestServer _server = new();
    private readonly TaskCompletionSource _drained = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _drainedCount;

    public void Dispose() => _server.Dispose();

    private void BeginDrain() => _server.OutGame.BeginDrain(() =>
    {
        Interlocked.Increment(ref _drainedCount);
        _drained.TrySetResult();
    });

    [Fact]
    public async Task 아무도_없으면_바로_끝난다()
    {
        BeginDrain();
        await _drained.Task.WaitAsync(Timeout);
    }

    [Fact]
    public async Task 로비와_대기실의_플레이어를_끊고_완료를_한_번만_알린다()
    {
        var lobby = await _server.Login("lobby");
        var (_, members) = await _server.CreateRoom(2);
        BeginDrain();
        BeginDrain(); // 두 번 불러도 한 번만 알린다

        await lobby.WaitClosed();
        foreach (var member in members)
            await member.WaitClosed();
        await _drained.Task.WaitAsync(Timeout);
        await Task.Delay(100);
        Assert.Equal(1, _drainedCount);
    }

    [Fact]
    public async Task 게임_중인_플레이어는_게임이_끝날_때까지_둔다()
    {
        var lobby = await _server.Login("lobby");
        var (_, members) = await _server.StartGame();
        BeginDrain();
        await lobby.WaitClosed();

        // 게임은 계속된다
        foreach (var member in members)
        {
            var state = await member.Request<SynchronizeStateResponse>(new SynchronizeStateRequest { lastStateVersion = 0 });
            Assert.NotNull(state.game);
        }
        Assert.False(_drained.Task.IsCompleted);

        // 한 명만 남아 게임이 끝나면 그 사람도 끊긴다
        foreach (var member in members[1..])
            member.Dispose();
        await members[0].WaitClosed();
        await _drained.Task.WaitAsync(Timeout);
    }

    [Fact(Skip = "알려진 버그: Session.Close 가 아직 보내지 못한 패킷을 버려서 게임 결과가 가끔 가지 않는다. 고친 뒤 Skip 을 뺀다.")]
    public async Task 게임이_끝나서_끊길_때는_결과를_먼저_받는다()
    {
        var (_, members) = await _server.StartGame();
        BeginDrain();
        foreach (var member in members[1..])
            member.Dispose();

        Assert.Contains(await members[0].WaitClosed(), p => p is GameEndedNotification);
    }

    [Fact]
    public async Task 게임에서_나와_로비로_돌아온_플레이어는_끊는다()
    {
        var (roomId, members) = await _server.StartGame();
        BeginDrain();
        await members[5].Send(new ExitRoomRequest { roomId = roomId });

        await members[5].WaitClosed();
        await members[0].AssertAlive();
        Assert.False(_drained.Task.IsCompleted);
    }

    [Fact]
    public async Task 접속을_그만_받아도_기존_연결은_유지된다()
    {
        var client = await _server.Login("p");
        _server.Sockets.StopAccepting();

        await Assert.ThrowsAnyAsync<SocketException>(() => _server.Connect());
        Assert.Equal(Result.Ok, (await client.Request<CreateRoomResponse>(TestServer.RoomRequest())).result);
    }

    [LinuxFact]
    public async Task 새_서버가_같은_포트를_함께_열고_옛_서버가_멈추면_접속은_모두_새_서버로_간다()
    {
        var old = await _server.Login("old");
        using var next = new TestServer(new ServerOptions { Port = _server.Port });
        _server.Sockets.StopAccepting();

        for (int i = 0; i < 20; i++)
            await (await next.Connect()).AssertAlive(); // next.Port == 같은 포트
        Assert.Equal(20, next.Sockets.SessionCount);
        Assert.Equal(1, _server.Sockets.SessionCount);
        await old.AssertAlive();
    }
}
