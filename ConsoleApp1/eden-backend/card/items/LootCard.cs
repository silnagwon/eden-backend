using EdenBackend.Card.Interfaces;

namespace EdenBackend.Card.Items;

public sealed class LootCard() : BaseCard(CardId.LootCard, 0, 0), ILootEffect
{
    public void ApplyEffect(Player owner, Player target, ushort cardInstanceId, CardManager manager)
    {
        throw new NotImplementedException();
    }

    public bool CheckEffect(Player owner, Player target, ushort cardInstanceId, CardManager manager)
    {
        throw new NotImplementedException();
    }
}