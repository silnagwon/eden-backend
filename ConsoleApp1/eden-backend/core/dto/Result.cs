namespace EdenBackend.Core.Dto;

/// <summary>요청 처리 결과. 응답 패킷(…Res)에 담긴다.</summary>
public enum Result : byte
{
    Ok = 0,

    // 접속 / 플레이어
    NotInitialized,
    AlreadyInitialized,
    InvalidNickname,
    NicknameRequired,

    // 방
    InvalidRoomName,
    InvalidRoomSettings,
    InvalidPassword,
    AlreadyInRoom,
    NotInRoom,
    RoomNotFound,
    WrongPassword,
    RoomFull,
    GameInProgress,
    NotOwner,
    NotEnoughPlayers,
    NotAllReady,
    TargetNotFound,
    CannotKickSelf,
    InvalidState,
}

/// <summary>게임 중 탈락 사유.</summary>
public enum EliminateReason : byte
{
    Left,
    Disconnected,
}
