using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Ingame</i>
/// 밤에 제출된 카드의 처리 결과. 밤이 끝날 때 전원에게 보낸다. (제출이 없어도 보냄)
/// 효과와 대상만 공개하고 낸 사람은 알리지 않는다. 방어 / 보급 사용은 대상이 곧 낸 사람이라 담지 않는다.
/// </summary>
[MemoryPackable]
public partial class NightResultNotification : IPacket
{
    public required uint round;
    public required uint cycle;
    public required NightEffect[] effects;    // 종류, 대상 순으로 정렬됨 (제출 순서 아님)
    public required uint[] faintedPlayerIds;  // 이번 밤에 기절한 사람
    public required PlayerHp[] hps;           // 처리 후 전원의 체력
}

public enum NightEffectType : byte
{
    Attacked = 0,      // 공격받음. amount = 줄어든 체력
    AttackBlocked = 1, // 공격이 방어에 막힘
    Healed = 2,        // 회복됨. amount = 늘어난 체력
    Looted = 3,        // 손패 1장을 빼앗김
}

[MemoryPackable]
public partial class NightEffect
{
    public required NightEffectType type;
    public required uint targetPlayerId;
    public required uint amount; // 공격 / 회복만. 나머지는 0
}

[MemoryPackable]
public partial class PlayerHp
{
    public required uint playerId;
    public required uint hp; // 0 이면 기절
}
