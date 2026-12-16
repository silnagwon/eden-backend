using EdenBackend.Card.Interfaces;

namespace EdenBackend.Card.Items;

public sealed class DistributionCard() : BaseCard(CardId.DistributionCard, 0, 0), IDistributionEffect
{
    public void ApplyEffect(Player player, CardManager manager)
    {
        // TODO: Card 랜덤 발급은 나중에 구현합니다.
        player.Cards.Add(manager.CreateCard(CardId.AttackCard));
        player.Cards.Add(manager.CreateCard(CardId.AttackCard));
    }

    // 조건 없이 무조건 실행 가능합니다.
    public bool CheckEffect(Player player, CardManager manager)
    {
        return true;
    }
}