using EdenBackend.Card.Interfaces;
using EdenBackend.InGame;

namespace EdenBackend.Card.Items;

public sealed class LootCard() : BaseCard(CardId.LootCard), ILootEffect
{
    // 교체 완료에 대한 응답은 외부에서 수행하길 바랍니다.
    public void ApplyEffect(InGamePlayer owner, InGamePlayer target, CardManager manager)
    {
        if (!CheckEffect(owner, target, manager))
            return;

        var index = Random.Shared.Next(target.Cards.Count);
        var card = target.Cards[index];
        target.Cards.RemoveAt(index);
        owner.Cards.Add(card);
    }

    // 자기 자신, 기절한 대상(기획상 약탈 불가), 손패가 없는 대상은 약탈할 수 없습니다.
    public bool CheckEffect(InGamePlayer owner, InGamePlayer target, CardManager manager)
    {
        return owner != target && target.Hp > 0 && target.Cards.Count > 0;
    }
}