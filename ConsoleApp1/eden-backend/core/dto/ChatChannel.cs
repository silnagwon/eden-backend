namespace EdenBackend.Core.Dto;

/// <summary>
/// 채팅이 오간 채널. 패킷에 그대로 실리므로 값은 명시한다. (0 은 비워 둠)
///
///   All     : 대기실, 게임 중 아침(생존자), 페이즈 사이. 방 전원이 받는다.
///   Fainted : 게임 중 기절자가 보낸 채팅. 기절자끼리만 받는다.
///   Mafia   : 밤에 살아 있는 마피아가 보낸 채팅. 살아 있는 마피아와 기절자가 받는다.
///
/// 기절자는 생존자 채팅(All, Mafia)을 볼 수 있지만, 기절자 채팅은 생존자에게 보이지 않는다.
/// </summary>
public enum ChatChannel : byte
{
    All = 1,
    Fainted = 2,
    Mafia = 3,
}
