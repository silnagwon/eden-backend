namespace EdenBackend.Core.Dto;

/// <summary>
/// 패킷 id. 전체에서 고유하며, 소속(target)은 PacketRegistry.Init 에서 함께 등록한다.
///   1xxx : OutGame (로비/방 관리)
///   2xxx : InGame  (방 게임 진행)
///   x0xx : 클라 → 서버 요청 / 응답,  x05x : 서버 → 클라 알림
/// </summary>
public enum PacketId : ushort
{
    // ---- OutGame ----
    InitCompleteReq = 1001,
    InitCompleteRes = 1002,
    SetNicknameReq = 1003,
    SetNicknameRes = 1004,
    RoomListReq = 1005,
    RoomListRes = 1006,
    CreateRoomReq = 1007,
    CreateRoomRes = 1008,
    JoinRoomReq = 1009,
    JoinRoomRes = 1010,
    LeaveRoomReq = 1011,
    LeaveRoomRes = 1012,
    DeleteRoomReq = 1013,
    DeleteRoomRes = 1014,
    ReadyReq = 1015,
    ReadyRes = 1016,
    StartGameReq = 1017,
    StartGameRes = 1018,
    KickReq = 1019,
    KickRes = 1020,
    ChatReq = 1021,

    RoomStateNotify = 1051,
    KickedNotify = 1052,
    RoomDeletedNotify = 1053,
    ChatNotify = 1054,

    // ---- InGame ----
    MorningCardUseReq = 2001,
    MorningDefenseReactReq = 2002,
    EndTurnReq = 2003,
    NightCardSubmitReq = 2004,
    NightCardSkipReq = 2005,
    DiscardExcessReq = 2006,
    PoliceAbilityReq = 2007,
    ResyncReq = 2008,

    GameStartedNotify = 2051,
    PlayerEliminatedNotify = 2052,
    GameEndedNotify = 2053,
}
