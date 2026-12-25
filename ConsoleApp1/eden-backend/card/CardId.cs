namespace EdenBackend.Card;

/// <summary>
/// 카드의 ID를 정의하는 enum입니다.<br />
/// 공격: 1xx, 방어: 2xx, 회복: 3xx, 약탈: 4xx, 보급: 5xx
/// </summary>
public enum CardId : short
{
    // TODO: 카드 종류 및 스탯과 기능 결정 후 ID 등록
    // 임시 구현입니다.
    AttackCard = 100,
    DefenseCard = 200,
    HealCard = 300,
    LootCard = 400,
    DistributionCard = 500
}

public static class CardIdExtensions
{
    private const int IdsPerType = 100; // 1xx 공격, 2xx 방어 . . .

    public static CardType GetCardType(this CardId cardId) => ((short)cardId / IdsPerType) switch
    {
        1 => CardType.Attack,
        2 => CardType.Defense,
        3 => CardType.Heal,
        4 => CardType.Loot,
        5 => CardType.Distribution,
        _ => throw new ArgumentOutOfRangeException(nameof(cardId), cardId, "unknown card type"),
    };
}