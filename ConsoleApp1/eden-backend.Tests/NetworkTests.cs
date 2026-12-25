using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Core.Dto.Response;
using EdenBackend.Core.Sockets;

namespace EdenBackend.Tests;

/// <summary>접속, 프레이밍, 잘못된 패킷, 하트비트, 요청 제한.</summary>
public class NetworkTests
{
    private static readonly SetNicknameRequest Nickname = new() { nickname = "p" };

    [Fact]
    public async Task 잘게_나뉘거나_붙어서_온_패킷도_순서대로_처리한다()
    {
        using var server = new TestServer();
        var client = await server.Connect();
        byte[] frame = TestClient.Frame(Nickname);

        await client.SendRaw(frame[..3]);
        await Task.Delay(30);
        await client.SendRaw(frame[3..], TestClient.Frame(new GetAllRoomRequest()), frame);

        Assert.Equal(Result.Ok, (await client.Next<SetNicknameResponse>()).result);
        Assert.True((await client.Next<GetAllRoomResponse>()).isLast);
        Assert.Equal(Result.Ok, (await client.Next<SetNicknameResponse>()).result);
    }

    public static TheoryData<string> BadPackets =>
        ["없는 id", "다른 target", "최대 크기 초과", "헤더보다 작은 크기", "깨진 내용", "빈 닉네임", "범위 밖 색", "직업이 정원보다 많음"];

    [Theory]
    [MemberData(nameof(BadPackets))]
    public async Task 형식이_잘못된_패킷을_보내면_그_연결만_끊는다(string name)
    {
        using var server = new TestServer();
        var good = await server.Connect();
        var bad = await server.Connect();
        byte[] nickname = TestClient.Frame(Nickname);

        await bad.SendRaw(name switch
        {
            "없는 id" => [5, 0, 0xFF, 0xFF, 1],
            "다른 target" => [.. nickname[..4], (byte)PacketTarget.InGame, .. nickname[5..]],
            "최대 크기 초과" => [0xFF, 0xFF, .. nickname[2..]],
            "헤더보다 작은 크기" => [1, 0, .. nickname[2..]],
            "깨진 내용" => [6, 0, .. nickname[2..5], 0x7F],
            "빈 닉네임" => TestClient.Frame(new SetNicknameRequest { nickname = " " }),
            "범위 밖 색" => TestClient.Frame(new CustomizeCharacterRoomRequest { colorId = 13, faceId = 1, hatId = 0 }),
            _ => TestClient.Frame(TestServer.RoomRequest(maxPlayers: 6, mafia: uint.MaxValue)), // 더하면 넘치는 값
        });

        Assert.Empty(await bad.WaitClosed());
        await good.AssertAlive();
    }

    [Fact]
    public async Task 정원을_넘는_접속은_바로_끊는다()
    {
        using var server = new TestServer(new ServerOptions { Port = 0, MaxSessions = 2 });
        var first = await server.Connect();
        var second = await server.Connect();
        await first.AssertAlive();
        await second.AssertAlive();

        await (await server.Connect()).WaitClosed();
        await first.AssertAlive();
    }

    [Fact]
    public async Task 접속이_끊기면_방에서도_나간다()
    {
        using var server = new TestServer();
        var (_, members) = await server.CreateRoom(2);
        members[1].Dispose();

        var state = await members[0].Next<RoomStateNotification>(s => s.members.Length == 1);
        Assert.Equal(members[0].PlayerId, state.members[0].playerId);
    }

    [Fact]
    public async Task 하트비트를_보내다_멈춘_연결만_끊는다()
    {
        using var server = new TestServer(new ServerOptions { Port = 0, HeartbeatTimeout = TimeSpan.FromMilliseconds(300) });
        var never = await server.Login("never"); // 하트비트를 보낸 적이 없으면 적용하지 않는다
        var stopped = await server.Connect();
        await stopped.AssertAlive();

        await stopped.WaitClosed();
        await never.Request<SetNicknameResponse>(Nickname);
    }

    [Fact]
    public async Task 한꺼번에_너무_많이_보내면_넘는_요청은_버리고_계속_보내면_끊는다()
    {
        using var server = new TestServer(new ServerOptions
        {
            Port = 0, MaxRequestsPerSecond = 1, RequestBurst = 3, RequestFloodLimit = 10,
        });
        var client = await server.Connect();
        byte[] frame = TestClient.Frame(new HeartbeatRequest());

        // 한 번에 보내므로 3개만 답하고 7개는 버린다. 연결은 유지된다
        await client.SendRaw(Enumerable.Repeat(frame, 10).ToArray());
        for (int i = 0; i < 3; i++)
            await client.Next<HeartbeatResponse>();
        await Task.Delay(100);
        Assert.Equal(1, server.Sockets.SessionCount);

        await client.SendRaw(Enumerable.Repeat(frame, 5).ToArray());
        Assert.Empty(await client.WaitClosed());
    }

    [Fact]
    public async Task 보낸_뒤_끊기는_쌓인_패킷을_순서대로_모두_보낸다()
    {
        using var server = new TestServer();
        var client = await server.Login("p");
        Assert.True(server.Sockets.TryGetSession(1, out var session));

        const uint count = 2000;
        for (uint i = 1; i <= count; i++)
            Assert.True(session!.Send(new KickedNotification { roomId = i }));
        session!.CloseAfterSend("test");
        Assert.False(session.Send(new KickedNotification { roomId = 0 })); // 이후의 전송은 받지 않는다

        var received = await client.WaitClosed();
        Assert.Equal(Enumerable.Range(1, (int)count).Select(i => (uint)i), received.Cast<KickedNotification>().Select(p => p.roomId));
        Assert.Equal("test", session.CloseReason);
    }

    [Fact]
    public async Task 보낸_뒤_끊기는_상대가_읽지_않으면_제한_시간_뒤에_끊는다()
    {
        using var server = new TestServer(new ServerOptions
        {
            Port = 0, MaxPendingSendBytes = long.MaxValue, CloseFlushTimeout = TimeSpan.FromMilliseconds(300),
        });
        await server.Login("p"); // 이후로 읽지 않는다
        Assert.True(server.Sockets.TryGetSession(1, out var session));

        for (int i = 0; i < 64; i++)
            session!.SendFrame(new byte[1024 * 1024]); // 소켓 버퍼에 다 들어가지 않는 양
        session!.CloseAfterSend("test");

        Assert.True(SpinWait.SpinUntil(() => server.Sockets.SessionCount == 0, TimeSpan.FromSeconds(10)));
        Assert.Equal("test (send timeout)", session.CloseReason);
    }

    // ---- RequestLimiter: 시간을 직접 넣어 확인한다 ----

    private static readonly ServerOptions Limits = new() { MaxRequestsPerSecond = 10, RequestBurst = 5, RequestFloodLimit = 8 };

    private static RequestLimitResult[] Check(RequestLimiter limiter, int count, long now) =>
        Enumerable.Range(0, count).Select(_ => limiter.Check(now)).ToArray();

    [Fact]
    public void 버스트까지_통과하고_그다음은_버리고_폭주하면_끊는다()
    {
        var results = Check(new RequestLimiter(Limits, now: 0), 9, now: 0);

        Assert.All(results[..5], r => Assert.Equal(RequestLimitResult.Allow, r));
        Assert.All(results[5..8], r => Assert.Equal(RequestLimitResult.Drop, r));
        Assert.Equal(RequestLimitResult.Disconnect, results[8]);
    }

    [Fact]
    public void 시간이_지나면_초당_허용량만큼_다시_보낼_수_있다()
    {
        var limiter = new RequestLimiter(Limits, now: 0);
        Check(limiter, 5, now: 0);

        // 0.2초에 2개 회복
        Assert.Equal([RequestLimitResult.Allow, RequestLimitResult.Allow, RequestLimitResult.Drop], Check(limiter, 3, now: 200));
    }

    [Fact]
    public void 허용_속도로_꾸준히_보내면_계속_통과한다()
    {
        var limiter = new RequestLimiter(Limits, now: 0);

        for (int i = 1; i <= 1000; i++)
            Assert.Equal(RequestLimitResult.Allow, limiter.Check(i * 100));
    }
}
