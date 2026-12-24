using EdenBackend.Card.Interfaces;
using EdenBackend.InGame;

namespace EdenBackend.Card.Items;

public sealed class DistributionCard() : BaseCard(CardId.DistributionCard), IDistributionEffect
{
    private const int DrawCount = 2; // 보급 1장으로 받는 카드 수

    public void ApplyEffect(InGamePlayer player, CardManager manager)
    {
        for (int i = 0; i < DrawCount; i++)
            player.Cards.Add(manager.CreateCardByRandom());
    }

    // 조건 없이 무조건 실행 가능합니다.
    public bool CheckEffect(InGamePlayer player, CardManager manager)
    {
        return true;
    }
}