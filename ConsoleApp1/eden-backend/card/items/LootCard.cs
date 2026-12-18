using EdenBackend.Card.Interfaces;

namespace EdenBackend.Card.Items;

public sealed class LootCard() : BaseCard(CardId.LootCard), ILootEffect
{
    // 교체 완료에 대한 응답은 외부에서 수행하길 바랍니다.
    public void ApplyEffect(Player owner, Player target, CardManager manager)
    {
        var index = Random.Shared.Next(target.Cards.Count);
        var card = target.Cards[index];
        target.Cards.RemoveAt(index);
        owner.Cards.Add(card);
    }

    // 조건 없이 무조건 실행 가능합니다.
    public bool CheckEffect(Player owner, Player target, CardManager manager)
    {
        return true;
    }
}