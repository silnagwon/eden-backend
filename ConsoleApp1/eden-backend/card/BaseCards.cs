namespace EdenBackend.Card;

// 인터페이스 조합에 따라 여러 기능을 더해가는 구조로 작성할 예정이기에 BaseCard를 class로 두었습니다.
// 모든 public property는 setter를 private로 둡니다.

/// <summary>
/// 모든 카드 클래스의 기본 구현입니다.
/// 여기에 추가로 interface를 구현시켜 원하는 형태를 잡으시면 됩니다.
/// </summary>
public abstract class BaseCard
{
    public CardId CardId { get; private set; }
    public CardType CardType { get; private set; } // ID를 통해 직접 구할 필요 없이 가져올 수 있도록 제공하는 property입니다
    
    // stats
    public ushort AttackStat { get; private set; }
    public ushort HealthStat { get; private set; }

    public BaseCard(CardId cardId, ushort atk, ushort heal)
    {
        CardId = cardId;
        CardType = cardId.GetCardType();

        AttackStat = atk;
        HealthStat = heal;
    }
}