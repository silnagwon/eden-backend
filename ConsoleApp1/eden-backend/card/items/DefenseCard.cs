using EdenBackend.Card.Interfaces;
using EdenBackend.InGame;
using EdenBackend.InGame.Utils;

namespace EdenBackend.Card.Items;

public sealed class DefenseCard() : BaseCard(CardId.DefenseCard), IDefenseEffect
{
    public void ApplyEffect(InGamePlayer player)
    {
        player.GuardCount++;
    }

    // 조건 없이 무조건 실행 가능합니다.
    public bool CheckEffect(InGamePlayer player)
    {
        return true;
    }
}
