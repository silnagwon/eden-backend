using EdenBackend.Card.Interfaces;

namespace EdenBackend.Card.Items;

public sealed class DistributionCard() : BaseCard(CardId.DistributionCard, 0, 0), IDistributionEffect
{
    public void ApplyEffect(Player player, CardManager manager)
    {
        throw new NotImplementedException();
    }

    public bool CheckEffect(Player player, CardManager manager)
    {
        throw new NotImplementedException();
    }
}