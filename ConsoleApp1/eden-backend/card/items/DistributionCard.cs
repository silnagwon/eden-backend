using EdenBackend.Card.Interfaces;

namespace EdenBackend.Card.Items;

public sealed class DistributionCard() : BaseCard(CardId.DistributionCard), IDistributionEffect
{
    public void ApplyEffect(Player player, CardManager manager)
    {
        player.Cards.Add(manager.CreateCardByRandom());
        player.Cards.Add(manager.CreateCardByRandom());
    }

    // 조건 없이 무조건 실행 가능합니다.
    public bool CheckEffect(Player player, CardManager manager)
    {
        return true;
    }
}