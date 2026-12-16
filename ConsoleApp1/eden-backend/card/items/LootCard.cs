using EdenBackend.Card.Interfaces;

namespace EdenBackend.Card.Items;

public sealed class LootCard() : BaseCard(CardId.LootCard, 0, 0), ILootEffect
{
    // 교체 완료에 대한 응답은 외부에서 수행하길 바랍니다.
    public void ApplyEffect(Player owner, Player target, ushort cardInstanceId, CardManager manager)
    {
        if (!_GetCardCurrentIndex(target, cardInstanceId, manager, out var index))
        {
            throw new KeyNotFoundException($"Card {cardInstanceId} not found");
        }
        
        var card = target.Cards[cardInstanceId];
        target.Cards.RemoveAt(index);
        owner.Cards.Add(card);
    }

    public bool CheckEffect(Player owner, Player target, ushort cardInstanceId, CardManager manager)
    {
        BaseCard card;
        try
        {
            card = manager.GetCardById(cardInstanceId);
        }
        catch (Exception e)
        {
            return false;
        }

        if (_GetCardCurrentIndex(target, cardInstanceId, manager) == -1)
        {
            return false;
        }

        return true;
    }

    private int _GetCardCurrentIndex(Player target, ushort cardInstanceId, CardManager manager)
    {
        _GetCardCurrentIndex(target, cardInstanceId, manager, out var index);
        return index;
    }

    private bool _GetCardCurrentIndex(Player target, ushort cardInstanceId, CardManager manager, out int index)
    {
        var card = manager.GetCardById(cardInstanceId);
        index = target.Cards.FindIndex((BaseCard v) => v == card);

        return index != -1;
    }
}