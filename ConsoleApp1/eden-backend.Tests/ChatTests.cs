using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.InGame;

namespace EdenBackend.Tests;

/// <summary>채팅 채널과 제한. (Room.Lobby.cs OnChat)</summary>
public class ChatTests
{
    private static void Chat(TestRoom room, uint playerId, string message = "hi") =>
        room.Send(playerId, new ChatRequest { message = message });

    /// <summary>채팅이 이 채널로 정확히 이 사람들에게만 갔는지.</summary>
    private static void AssertDelivered(TestRoom room, ChatChannel channel, params uint[] receivers)
    {
        for (uint id = 1; id <= 6; id++)
        {
            var chats = room.Received<ChatNotification>(id);
            if (receivers.Contains(id))
                Assert.Equal(channel, Assert.Single(chats).channel);
            else
                Assert.Empty(chats);
        }
    }

    [Fact]
    public void 대기실에서는_모두에게_보인다()
    {
        using var room = new TestRoom(start: false);
        Chat(room, 2, "  안녕  ");

        AssertDelivered(room, ChatChannel.All, 1, 2, 3, 4, 5, 6);
        var chat = room.Received<ChatNotification>(1)[0];
        Assert.Equal((2u, "player2", "안녕"), (chat.playerId, chat.nickname, chat.message));
    }

    [Fact]
    public void 이백_자를_넘으면_버린다()
    {
        using var room = new TestRoom(start: false);
        Chat(room, 2, new string('a', 201));
        AssertDelivered(room, ChatChannel.All);

        Chat(room, 2, new string('a', 200));
        AssertDelivered(room, ChatChannel.All, 1, 2, 3, 4, 5, 6);
    }

    [Fact]
    public void 아침에_생존자의_채팅은_기절자를_포함해_모두에게_보인다()
    {
        using var room = TestRoom.AtMorning();
        room[3].Hp = 0;
        Chat(room, 1);

        AssertDelivered(room, ChatChannel.All, 1, 2, 3, 4, 5, 6);
    }

    [Fact]
    public void 기절자의_채팅은_기절자에게만_보인다()
    {
        using var room = TestRoom.AtMorning();
        room[3].Hp = room[4].Hp = 0;
        Chat(room, 3);

        AssertDelivered(room, ChatChannel.Fainted, 3, 4);
    }

    [Fact]
    public void 밤에_시민은_채팅할_수_없다()
    {
        using var room = TestRoom.AtNight();
        Chat(room, 1);

        AssertDelivered(room, ChatChannel.All);
    }

    [Fact]
    public void 밤에_마피아의_채팅은_마피아와_기절자에게만_보인다()
    {
        using var room = TestRoom.AtNight();
        room[1].Job = room[2].Job = PlayerJob.MAFIA;
        room[3].Hp = 0;
        Chat(room, 1);

        AssertDelivered(room, ChatChannel.Mafia, 1, 2, 3);
    }

    [Fact]
    public void 밤에_기절한_마피아는_기절자_채팅만_쓴다()
    {
        using var room = TestRoom.AtNight();
        room[1].Job = room[2].Job = PlayerJob.MAFIA;
        room[1].Hp = room[3].Hp = 0;
        Chat(room, 1);

        AssertDelivered(room, ChatChannel.Fainted, 1, 3);
    }
}
