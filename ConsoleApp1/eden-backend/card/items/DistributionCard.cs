using EdenBackend.Card.Interfaces;

namespace EdenBackend.Card.Items;

public class DistributionCard() : BaseCard(CardId.DistributionCard, 0, 0), Effectable
{
    public void ApplyEffect()
    {
        throw new NotImplementedException();
    }

    public bool CheckEffect()
    {
        throw new NotImplementedException();
    }
}