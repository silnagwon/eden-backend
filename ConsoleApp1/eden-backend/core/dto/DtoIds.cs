namespace EdenBackend.Core.Dto;

/// <summary>
/// 임시용입니다.
/// </summary>
public enum RequestIds
{
    // Outgame
    GetAllRoom,
    CreateRoom,
    JoinRoom,
    ExitRoom,
    RemoveRoom,
    CustomizeCharacter,
    StartGame,
    
    // Ingame
    UseCardMorning,
    GuardAttackMorning,
    EndTurn,
    UseCardNight,
    UseNoCardNight,
    DiscardCard,
    UsePoliceActive,
    Chat,
    SynchronizeState
}

// ResponseIds는 Response 정의와 함께 생성됩니다.