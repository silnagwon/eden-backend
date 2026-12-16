using EdenBackend.Card.Interfaces;

namespace EdenBackend.Card.Items;

public sealed class DefenseCard() : BaseCard(CardId.DefenseCard, 0, 0), IDefenseEffect
{
    public void ApplyEffect(Player player)
    {
        player.IsGuarded = true;
    }

    // 조건 없이 무조건 실행 가능합니다.
    public bool CheckEffect(Player player)
    {
        return true;
    }
}
