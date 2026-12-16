using EdenBackend.Card.Items;

namespace EdenBackend.Card;

public class CardManager
{
    private uint _cardId = 0;
    private readonly Dictionary<CardId, Func<BaseCard>> _cardGenerators;
    private readonly Dictionary<uint, BaseCard> _byIds;

    public CardManager()
    {
        _cardGenerators = new Dictionary<CardId, Func<BaseCard>>();
        _byIds = new Dictionary<uint, BaseCard>();
        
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
        _cardGenerators.TryAdd(cardId, () =>
        {
            var card = new T();
            _byIds.TryAdd(_cardId++, card);

            return card;
        }); // 반환값은 사용하지 않습니다

        return this;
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
        if (!_byIds.TryGetValue(id, out var card))
        {
            throw new KeyNotFoundException($"Card {id} not found");
        }

        if (card is not T typedCard)
        {
            throw new InvalidCastException($"Card {id} isn't assignable to {typeof(T).Name}");
        }
        
        return typedCard;
    }
}