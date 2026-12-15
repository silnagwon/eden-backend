using EdenBackend.Card.Items;

namespace EdenBackend.Card;

public static class CardSimpleFactory
{
    private static Dictionary<CardId, Func<BaseCard>> _cards;

    static CardSimpleFactory()
    {
        _cards = new Dictionary<CardId, Func<BaseCard>>();
        
        _Init();
    }

    private static void _Init()
    {
        Register<AttackCard>(CardId.AttackCard);
        Register<DefenseCard>(CardId.DefenseCard);
        Register<HealCard>(CardId.HealCard);
        Register<LootCard>(CardId.LootCard);
        Register<DistributionCard>(CardId.DistributionCard);
    }

    public static void Register<T>(CardId cardId) where T : BaseCard, new()
    {
        _cards.TryAdd(cardId, () => new T()); // 반환값은 사용하지 않습니다
    }

    // 오버로드로 나중에 동적 확인할 수 있도록 준비해두었습니다
    public static BaseCard CreateCard(CardId cardId)
    {
        return CreateCard<BaseCard>(cardId);
    }

    public static T CreateCard<T>(CardId cardId) where T : BaseCard
    {
        if (!_cards.TryGetValue(cardId, out var func))
        {
            throw new KeyNotFoundException($"Card {cardId} not found");
        }

        if (func is not Func<T> typedFunc)
        {
            throw new InvalidCastException($"Card {cardId} isn't assignable to {typeof(Func<T>)}");
        }
        
        return typedFunc();
    }
}