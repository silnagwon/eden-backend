using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Response;

namespace EdenBackend.InGame;

/// <summary>
/// 게임 중 채팅 규칙. 누가 어느 채널에 쓰고 읽을 수 있는지만 정하고, 전송은 방이 한다. (logics/Room.Lobby.cs 의 OnChat)
/// 채널의 뜻은 <see cref="ChatChannel" /> 참고.
/// </summary>
internal sealed partial class Game
{
    /// <summary>채팅을 보낼 수 있으면 채널을 정하고 채팅 이벤트를 발생시킨다. 참가자가 아니거나 지금 쓸 수 없으면 false.</summary>
    internal bool TryChat(uint senderId, string message, out ChatChannel channel)
    {
        channel = default;
        if (!_gamePlayers.TryGetValue(senderId, out var sender))
            return false; // 탈락 직후 도착 등
        if (ResolveChatChannel(sender) is not { } resolved)
            return false; // 밤의 생존 비마피아

        channel = resolved;
        sender.RaiseChatting(message);
        return true;
    }

    /// <summary>
    /// 보낸 사람이 지금 쓸 수 있는 채널. 못 쓰면 null.
    ///   기절자 (페이즈 무관)       : Fainted   (기절한 마피아도 마피아 채팅에서 빠진다)
    ///   생존자, 아침 / 페이즈 사이 : All
    ///   생존자, 밤                 : 마피아면 Mafia, 아니면 불가
    /// </summary>
    private ChatChannel? ResolveChatChannel(InGamePlayer sender)
    {
        if (!sender.IsStanding) return ChatChannel.Fainted;
        if (_phase != GamePhase.Night) return ChatChannel.All;
        return sender.Job == PlayerJob.MAFIA ? ChatChannel.Mafia : null;
    }

    /// <summary>기절자는 생존자 채팅(All, Mafia)도 볼 수 있다. 기절자 채팅은 기절자만 본다.</summary>
    internal bool CanReceiveChat(uint receiverId, ChatChannel channel)
    {
        if (channel == ChatChannel.All)
            return true;
        if (!_gamePlayers.TryGetValue(receiverId, out var gp))
            return false;
        if (!gp.IsStanding)
            return true; // 기절자: Fainted, Mafia 모두 받음
        return channel == ChatChannel.Mafia && gp.Job == PlayerJob.MAFIA;
    }
}
