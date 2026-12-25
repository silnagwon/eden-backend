using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Core.Dto.Response;

namespace EdenBackend.Tests;

/// <summary>닉네임, 커스터마이징, 방 생성 / 참가 / 퇴장 / 준비 / 시작 / 강퇴 / 제거. 실제 서버에 붙어서 확인한다.</summary>
public sealed class LobbyTests : IDisposable
{
    private readonly TestServer _server = new();

    public void Dispose() => _server.Dispose();

    private static async Task<Result> Join(TestClient client, uint roomId, string? password = null) =>
        (await client.Request<JoinRoomResponse>(new JoinRoomRequest { roomId = roomId, password = password })).result;

    private static async Task<RoomSummary[]> ListRooms(TestClient client)
    {
        var rooms = new List<RoomSummary>();
        await client.Send(new GetAllRoomRequest());
        GetAllRoomResponse response;
        do
        {
            response = await client.Next<GetAllRoomResponse>();
            rooms.AddRange(response.rooms);
        } while (!response.isLast);
        return rooms.ToArray();
    }

    // ---- 플레이어 ----

    [Fact]
    public async Task 닉네임은_16자까지고_앞뒤_공백은_뺀다()
    {
        var client = await _server.Connect();
        Assert.Equal(Result.InvalidNickname,
            (await client.Request<SetNicknameResponse>(new SetNicknameRequest { nickname = new string('a', 17) })).result);
        Assert.Equal(Result.Ok,
            (await client.Request<SetNicknameResponse>(new SetNicknameRequest { nickname = $" {new string('a', 16)} " })).result);

        await client.Send(TestServer.RoomRequest());
        Assert.Equal(new string('a', 16), Assert.Single((await client.Next<RoomStateNotification>()).members).nickname);
    }

    [Fact]
    public async Task 커스터마이징은_방에_반영되고_게임_중에는_바꿀_수_없다()
    {
        var request = new CustomizeCharacterRoomRequest { colorId = 3, faceId = 12, hatId = 0 };
        var (_, members) = await _server.CreateRoom(2);
        Assert.Equal(Result.Ok, (await members[1].Request<CustomizeCharacterResponse>(request)).result);
        var state = await members[0].Next<RoomStateNotification>(s => s.members.Any(m => m.colorId == 3));
        var changed = state.members.Single(m => m.playerId == members[1].PlayerId);
        Assert.Equal((3u, 12u, 0u), (changed.colorId, changed.faceId, changed.hatId));

        using var other = new TestServer();
        var (_, playing) = await other.StartGame();
        Assert.Equal(Result.GameInProgress, (await playing[1].Request<CustomizeCharacterResponse>(request)).result);
    }

    // ---- 생성 ----

    [Fact]
    public async Task 방을_만들면_방장이_되고_목록에_나온다()
    {
        var owner = await _server.Login("owner");
        var response = await owner.Request<CreateRoomResponse>(TestServer.RoomRequest(" 우리 방 ", 8, password: "pw"));
        var state = await owner.Next<RoomStateNotification>();
        Assert.Equal(Result.Ok, response.result);
        Assert.Equal((response.roomId, owner.PlayerId, false), (state.roomId, state.ownerId, state.isPlaying));

        var room = Assert.Single(await ListRooms(await _server.Connect()));
        Assert.Equal((response.roomId, "우리 방", "owner", 1u, 8u, true, false),
            (room.roomId, room.roomName, room.ownerNickname, room.memberCount, room.maxPlayers, room.hasPassword, room.isPlaying));
    }

    public static TheoryData<Result, string, uint, uint, string?> InvalidRooms => new()
    {
        { Result.InvalidRoomName, new string('a', 21), 6, 1, null },
        { Result.InvalidRoomSettings, "room", 5, 1, null }, // 최소 6명
        { Result.InvalidRoomSettings, "room", 6, 0, null }, // 마피아가 없음
        { Result.InvalidPassword, "room", 6, 1, new string('a', 33) },
    };

    [Theory]
    [MemberData(nameof(InvalidRooms))]
    public async Task 규칙에_맞지_않는_방은_만들_수_없다(Result expected, string name, uint maxPlayers, uint mafia, string? password)
    {
        var client = await _server.Login("p");
        var response = await client.Request<CreateRoomResponse>(TestServer.RoomRequest(name, maxPlayers, mafia, password));

        Assert.Equal((expected, 0u), (response.result, response.roomId));
        Assert.Empty(await ListRooms(client));
    }

    [Fact]
    public async Task 닉네임이_없거나_이미_방에_있으면_만들_수도_들어갈_수도_없다()
    {
        var (roomId, members) = await _server.CreateRoom();
        var nameless = await _server.Connect();

        Assert.Equal(Result.NicknameRequired, (await nameless.Request<CreateRoomResponse>(TestServer.RoomRequest())).result);
        Assert.Equal(Result.NicknameRequired, await Join(nameless, roomId));
        Assert.Equal(Result.AlreadyInRoom, (await members[0].Request<CreateRoomResponse>(TestServer.RoomRequest())).result);
        Assert.Equal(Result.AlreadyInRoom, await Join(members[0], roomId));
    }

    [Fact]
    public async Task 방이_많으면_목록을_40개씩_나눠_보낸다()
    {
        var clients = await Task.WhenAll(Enumerable.Range(0, 41).Select(async i =>
        {
            var client = await _server.Connect();
            await client.Send(new SetNicknameRequest { nickname = $"p{i}" });
            Assert.Equal(Result.Ok, (await client.Request<CreateRoomResponse>(TestServer.RoomRequest())).result);
            return client;
        }));

        var first = await clients[0].Request<GetAllRoomResponse>(new GetAllRoomRequest());
        var second = await clients[0].Next<GetAllRoomResponse>();
        Assert.Equal((40, false, 1, true), (first.rooms.Length, first.isLast, second.rooms.Length, second.isLast));
    }

    // ---- 참가 / 퇴장 ----

    [Fact]
    public async Task 비밀번호가_맞아야_들어갈_수_있고_틀린_뒤에_다시_시도할_수_있다()
    {
        var owner = await _server.Login("owner");
        uint roomId = (await owner.Request<CreateRoomResponse>(TestServer.RoomRequest(password: "pw"))).roomId;
        var guest = await _server.Login("guest");

        Assert.Equal(Result.WrongPassword, await Join(guest, roomId));
        Assert.Equal(Result.WrongPassword, await Join(guest, roomId, "PW"));
        Assert.Equal(Result.Ok, await Join(guest, roomId, "pw"));
        await owner.Next<RoomStateNotification>(s => s.members.Length == 2);
    }

    [Fact]
    public async Task 없는_방과_꽉_찬_방에는_들어갈_수_없다()
    {
        var (roomId, _) = await _server.CreateRoom(6);
        var guest = await _server.Login("guest");

        Assert.Equal(Result.RoomNotFound, await Join(guest, roomId + 100));
        Assert.Equal(Result.RoomFull, await Join(guest, roomId));
    }

    [Fact]
    public async Task 게임_중인_방에는_들어갈_수_없다()
    {
        var (roomId, members) = await _server.StartGame();
        await members[5].Request<ExitRoomResponse>(new ExitRoomRequest { roomId = roomId }); // 자리는 있음

        Assert.Equal(Result.GameInProgress, await Join(await _server.Login("guest"), roomId));
    }

    [Fact]
    public async Task 방장이_나가면_다음_사람이_방장이_되고_모두_나가면_방이_사라진다()
    {
        var (roomId, members) = await _server.CreateRoom(2);
        Assert.Equal(Result.NotInRoom,
            (await members[0].Request<ExitRoomResponse>(new ExitRoomRequest { roomId = roomId + 1 })).result);

        Assert.Equal(Result.Ok, (await members[0].Request<ExitRoomResponse>(new ExitRoomRequest { roomId = roomId })).result);
        var state = await members[1].Next<RoomStateNotification>(s => s.members.Length == 1);
        Assert.Equal(members[1].PlayerId, state.ownerId);

        Assert.Equal(Result.Ok, (await members[1].Request<ExitRoomResponse>(new ExitRoomRequest { roomId = roomId })).result);
        Assert.Empty(await ListRooms(members[1]));
        Assert.Equal(Result.RoomNotFound, await Join(members[0], roomId));
    }

    // ---- 준비 / 시작 ----

    [Fact]
    public async Task 방장은_준비할_수_없고_다른_사람의_준비는_모두에게_보인다()
    {
        var (_, members) = await _server.CreateRoom(2);

        Assert.Equal(Result.InvalidState, (await members[0].Request<ReadyResponse>(new ReadyRequest { isReady = true })).result);
        Assert.Equal(Result.Ok, (await members[1].Request<ReadyResponse>(new ReadyRequest { isReady = true })).result);
        await members[0].Next<RoomStateNotification>(s => s.members.Any(m => m.playerId == members[1].PlayerId && m.isReady));
        Assert.Equal(Result.Ok, (await members[1].Request<ReadyResponse>(new ReadyRequest { isReady = false })).result);
        await members[0].Next<RoomStateNotification>(s => s.members.All(m => !m.isReady));
    }

    [Fact]
    public async Task 여섯_명이_모두_준비해야_방장이_시작할_수_있다()
    {
        var (roomId, members) = await _server.CreateRoom(5);
        async Task<Result> Start(TestClient client) =>
            (await client.Request<StartGameResponse>(new StartGameRequest { roomId = roomId })).result;

        foreach (var member in members[1..])
            await member.Request<ReadyResponse>(new ReadyRequest { isReady = true });
        Assert.Equal(Result.NotEnoughPlayers, await Start(members[0]));

        var last = await _server.Login("last");
        Assert.Equal(Result.Ok, await Join(last, roomId));
        Assert.Equal(Result.NotAllReady, await Start(members[0]));

        await last.Request<ReadyResponse>(new ReadyRequest { isReady = true });
        Assert.Equal(Result.NotOwner, await Start(last));
        Assert.Equal(Result.Ok, await Start(members[0]));

        var started = await last.Next<GameStartedNotification>();
        Assert.Equal([.. members.Select(m => m.PlayerId), last.PlayerId], started.playerIds);
        Assert.Equal(Result.GameInProgress, await Start(members[0]));
    }

    [Fact]
    public async Task 직업_수가_참가자보다_많으면_시작할_수_없다()
    {
        var owner = await _server.Login("owner");
        uint roomId = (await owner.Request<CreateRoomResponse>(TestServer.RoomRequest(maxPlayers: 12, mafia: 5))).roomId; // 특수 직업 7
        for (int i = 0; i < 5; i++)
        {
            var member = await _server.Login($"m{i}");
            await Join(member, roomId);
            await member.Request<ReadyResponse>(new ReadyRequest { isReady = true });
        }

        Assert.Equal(Result.NotEnoughPlayers,
            (await owner.Request<StartGameResponse>(new StartGameRequest { roomId = roomId })).result);
    }

    // ---- 강퇴 / 제거 ----

    [Fact]
    public async Task 방장만_다른_사람을_강퇴할_수_있고_강퇴된_사람은_다시_들어올_수_있다()
    {
        var (roomId, members) = await _server.CreateRoom(2);
        async Task<Result> Kick(TestClient client, uint targetId) =>
            (await client.Request<KickResponse>(new KickRequest { targetPlayerId = targetId })).result;

        Assert.Equal(Result.NotOwner, await Kick(members[1], members[0].PlayerId));
        Assert.Equal(Result.CannotKickSelf, await Kick(members[0], members[0].PlayerId));
        Assert.Equal(Result.TargetNotFound, await Kick(members[0], 9999));

        Assert.Equal(Result.Ok, await Kick(members[0], members[1].PlayerId));
        Assert.Equal(roomId, (await members[1].Next<KickedNotification>()).roomId);
        Assert.Equal(Result.NotInRoom, (await members[1].Request<ReadyResponse>(new ReadyRequest { isReady = true })).result);
        Assert.Equal(Result.Ok, await Join(members[1], roomId));
    }

    [Fact]
    public async Task 방장이_방을_없애면_모두_나오고_다른_방에_들어갈_수_있다()
    {
        var (roomId, members) = await _server.CreateRoom(2);
        var request = new RemoveRoomRequest { roomId = roomId };

        Assert.Equal(Result.NotOwner, (await members[1].Request<RemoveRoomResponse>(request)).result);
        Assert.Equal(Result.Ok, (await members[0].Request<RemoveRoomResponse>(request)).result);
        Assert.Equal(roomId, (await members[1].Next<RoomRemovedNotification>()).roomId);
        Assert.Empty(await ListRooms(members[0]));
        Assert.Equal(Result.Ok, (await members[1].Request<CreateRoomResponse>(TestServer.RoomRequest())).result);
    }
}
