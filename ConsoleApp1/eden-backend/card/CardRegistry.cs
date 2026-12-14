namespace EdenBackend.Card;

// 생명주기 확인 및 목업에 유연하게끔 singleton pattern으로 구성합니다.
public sealed class CardRegistry
{
    private static CardRegistry? instance;
    
    private Dictionary<CardId, Func<BaseCard>> _cards;

    private CardRegistry()
    {
        _cards = new Dictionary<CardId, Func<BaseCard>>();
    }

    public static CardRegistry Get()
    {
        if (instance is null)
        {
            instance = new CardRegistry();
        }
        
        return instance;
    }

    public void Register<T>(CardId cardId) where T : BaseCard, new()
    {
        _cards.TryAdd(cardId, () => new T()); // 반환값은 사용하지 않습니다
    }

    // 오버로드로 나중에 동적 확인할 수 있도록 준비해두었습니다
    public BaseCard CreateCard(CardId cardId)
    {
        return CreateCard<BaseCard>(cardId);
    }

    public T CreateCard<T>(CardId cardId) where T : BaseCard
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