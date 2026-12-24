using EdenBackend.Core.Dto.Response;
using EdenBackend.InGame;

namespace EdenBackend.Card.Interfaces;

public interface IStat
{
    public ushort Attack { get; protected set; }
    public ushort Heal { get; protected set; }
}

public interface IStatApplier
{
    // 고정적으로 사용자 자신과 상대만을 받습니다.
    public void ApplyStat(InGamePlayer owner, InGamePlayer target);
}

public interface IPhaseStatApplier
{
    public void ApplyStat(InGamePlayer owner, InGamePlayer target, GamePhase phase);
}