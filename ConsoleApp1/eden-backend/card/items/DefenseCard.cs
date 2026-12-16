using EdenBackend.Card.Interfaces;

namespace EdenBackend.Card.Items;

public sealed class DefenseCard() : BaseCard(CardId.DefenseCard, 0, 0), IDefenseEffect
{
    public void ApplyEffect(Player player)
    {
        throw new NotImplementedException();
    }

    public bool CheckEffect(Player player)
    {
        throw new NotImplementedException();
    }
}
