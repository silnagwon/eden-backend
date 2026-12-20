using EdenBackend.Card.Interfaces;
using EdenBackend.InGame;

namespace EdenBackend.Card.Items;

public sealed class DistributionCard() : BaseCard(CardId.DistributionCard), IDistributionEffect
{
    public void ApplyEffect(InGamePlayer player, CardManager manager)
    {
        player.Cards.Add(manager.CreateCardByRandom());
        player.Cards.Add(manager.CreateCardByRandom());
    }

    // 조건 없이 무조건 실행 가능합니다.
    public bool CheckEffect(InGamePlayer player, CardManager manager)
    {
        return true;
    }
}