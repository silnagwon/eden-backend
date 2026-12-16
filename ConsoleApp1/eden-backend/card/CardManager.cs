using EdenBackend.Card.Items;

namespace EdenBackend.Card;

public struct CardWrapper
{
    public BaseCard Card;
    public uint Id;
    public Player CardOwner;
}

public class CardManager
{
    private uint _cardId = 0;
    private readonly Dictionary<CardId, Func<Player, CardWrapper>> _cardGenerators;
    private readonly Dictionary<uint, CardWrapper> _byIds;

    public CardManager()
    {
        _cardGenerators = new Dictionary<CardId, Func<Player, CardWrapper>>();
        _byIds = new Dictionary<uint, CardWrapper>();
        
        _Init();
    }

    private void _Init()
    {
        this.Register<AttackCard>(CardId.AttackCard)
            .Register<DefenseCard>(CardId.DefenseCard)
            .Register<HealCard>(CardId.HealCard)
            .Register<LootCard>(CardId.LootCard)
            .Register<DistributionCard>(CardId.DistributionCard);
    }

    // 체이닝으로 등록 가능하도록 구성해 두었습니다.
    public CardManager Register<T>(CardId cardId) where T : BaseCard, new()
    {
        _cardGenerators.TryAdd(cardId, (Player owner) => MakeAndSet<T>(owner)); // 반환값은 사용하지 않습니다

        return this;
    }

    private CardWrapper MakeAndSet<T>(Player owner) where T : BaseCard, new()
    {
        var wrapper = new CardWrapper()
        {
            Card = new T(),
            Id = _cardId++,
            CardOwner =  owner
        };
        _byIds.TryAdd(wrapper.Id, wrapper);

        return wrapper;
    }

    // 오버로드로 나중에 동적 확인할 수 있도록 준비해두었습니다
    public BaseCard CreateCard(CardId cardId, Player owner)
    {
        return CreateCard<BaseCard>(cardId, owner);
    }

    public T CreateCard<T>(CardId cardId, Player owner) where T : BaseCard
    {
        if (!_cardGenerators.TryGetValue(cardId, out var func))
        {
            throw new KeyNotFoundException($"Card {cardId} not found");
        }

        if (func is not Func<Player, T> typedFunc)
        {
            throw new InvalidCastException($"Card {cardId} isn't assignable to {typeof(T).Name}");
        }
        
        return typedFunc(owner);
    }

    public BaseCard GetCardById(uint id)
    {
        return GetCardById<BaseCard>(id);
    }

    // 이미 생성한 카드에 대하여 카드만 가져옵니다.
    public T GetCardById<T>(uint id) where T : BaseCard
    {
        if (!_byIds.TryGetValue(id, out var wrapper))
        {
            throw new KeyNotFoundException($"Card {id} not found");
        }

        if (wrapper.Card is not T card)
        {
            throw new InvalidCastException($"Card {id} isn't assignable to {typeof(T).Name}");
        }
        
        return card;
    }

    /// <summary>
    /// 해당 카드의 소유자가 누구인가?
    /// </summary>
    public Player GetCardOwnerById(uint id)
    {
        if (!_byIds.TryGetValue(id, out var wrapper))
        {
            throw new KeyNotFoundException($"Card {id} not found");
        }
        
        return wrapper.CardOwner;
    }
}