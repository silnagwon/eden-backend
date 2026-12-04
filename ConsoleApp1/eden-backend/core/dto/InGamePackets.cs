using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto;

// =====================================================================
// InGame 패킷 (target = InGame). 플레이어가 속한 방의 액터로 전달된다.
// =====================================================================

// ---- 아침
[MemoryPackable] public partial class MorningCardUseReq : IPacket
{
    public int CardInstanceId { get; set; }
    /// <summary>공격/회복(자신 포함)/약탈은 필요, 방어/보급은 null.</summary>
    public int? TargetPlayerId { get; set; }
    public int TurnId { get; set; }
}

/// <summary>아침 공격에 대한 방어 반응.</summary>
[MemoryPackable] public partial class MorningDefenseReactReq : IPacket
{
    public int AttackId { get; set; }
    public bool UseDefense { get; set; }
    public int? CardInstanceId { get; set; }
}

[MemoryPackable] public partial class EndTurnReq : IPacket
{
    public int TurnId { get; set; }
}

[MemoryPackable] public partial class DiscardExcessReq : IPacket
{
    public int[] CardInstanceIds { get; set; } = [];
    public int TurnId { get; set; }
}

// ---- 밤
[MemoryPackable] public partial class NightCardSubmitReq : IPacket
{
    public int CardInstanceId { get; set; }
    public int? TargetPlayerId { get; set; }
    public int PhaseId { get; set; }
}

[MemoryPackable] public partial class NightCardSkipReq : IPacket
{
    public int PhaseId { get; set; }
}

[MemoryPackable] public partial class PoliceAbilityReq : IPacket
{
    public int DiscardCardInstanceId { get; set; }
    public int TargetPlayerId { get; set; }
    public int PhaseId { get; set; }
}

// ---- 동기화
[MemoryPackable] public partial class ResyncReq : IPacket
{
    public int LastStateVersion { get; set; }
}

// ---- 서버 → 클라 알림
[MemoryPackable] public partial class GameStartedNotify : IPacket
{
    public int RoomId { get; set; }
    public int[] PlayerIds { get; set; } = [];
}

[MemoryPackable] public partial class PlayerEliminatedNotify : IPacket
{
    public int PlayerId { get; set; }
    public EliminateReason Reason { get; set; }
}

[MemoryPackable] public partial class GameEndedNotify : IPacket
{
    public int RoomId { get; set; }
    // TODO: 승패 판정 결과 (승리 진영, 점수 등)
}
