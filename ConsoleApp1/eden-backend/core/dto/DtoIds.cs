namespace EdenBackend.Core.Dto;

// 패킷 헤더의 id 필드(ushort). Request / Response 를 합쳐 전체에서 고유해야 한다.
// 값이 곧 프로토콜이므로 암묵적 순번이 아니라 명시값을 쓴다. (중간에 항목을 추가해도 기존 값이 밀리지 않도록)
//   1xxx : Request  (클라 → 서버)
//   2xxx : Response (서버 → 클라, 요청에 대한 응답)
//   3xxx : Notification (서버 → 클라, 요청 없이 보내는 알림)
// 소속(OutGame / InGame)은 PacketRegistry.Init 에서 함께 등록한다.

/// <summary>
/// 임시용입니다.
/// </summary>
public enum RequestIds : ushort
{
    // Outgame
    GetAllRoom = 1001,
    CreateRoom = 1002,
    JoinRoom = 1003,
    ExitRoom = 1004,
    RemoveRoom = 1005,
    CustomizeCharacter = 1006,
    StartGame = 1007,
    SetNickname = 1008,
    Ready = 1009,
    Kick = 1010,
    Heartbeat = 1011,
    ResumeSession = 1012,

    // Ingame
    UseCardMorning = 1101,
    GuardAttackMorning = 1102,
    EndTurn = 1103,
    UseCardNight = 1104,
    UseNoCardNight = 1105,
    DiscardCard = 1106,
    UsePoliceActive = 1107,
    Chat = 1108,
    SynchronizeState = 1109,
}

public enum ResponseIds : ushort
{
    // Outgame - 응답
    GetAllRoom = 2001,
    CreateRoom = 2002,
    JoinRoom = 2003,
    ExitRoom = 2004,
    RemoveRoom = 2005,
    CustomizeCharacter = 2006,
    StartGame = 2007,
    SetNickname = 2008,
    Ready = 2009,
    Kick = 2010,
    Heartbeat = 2011,
    ResumeSession = 2012,

    // Ingame - 응답
    SynchronizeState = 2101, // logics/Game.Sync.cs

    // Outgame - 알림
    RoomState = 3001,
    Kicked = 3002,
    RoomRemoved = 3003,

    // Ingame - 손패 알림 (logics/Game.Hand.cs)
    HandUpdated = 3109,
    DiscardRequired = 3110,

    // Ingame - 진행 알림 (Game.cs)
    RoundStarted = 3122,
    NightStarted = 3111,
    NightResult = 3120, // logics/Game.Night.cs
    PoliceResult = 3121, // logics/Game.Night.cs
    MorningStarted = 3112,
    TurnStarted = 3113,

    // Ingame - 알림
    GameStarted = 3101,
    PlayerEliminated = 3102,
    GameEnded = 3103,
    Chat = 3104,
    QuestAssigned = 3105,
    QuestCompleted = 3106,
    RoundResult = 3107,
    JobAssigned = 3108,

    // Ingame - 아침 카드 (logics/Game.Morning.cs)
    AttackGuardGuide = 3114,
    MorningCardUsed = 3115,
    MorningAttackResult = 3116,
}
