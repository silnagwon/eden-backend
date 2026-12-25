namespace EdenBackend.Card;

/// <summary>밤에 카드를 처리하는 순서. 위에서부터 처리한다. 기절은 모든 카드를 처리한 뒤 알린다.</summary>
public enum NightStep
{
    Guard,
    Steal,
    Supply,
    Heal,   // 공격보다 먼저다. 체력 1 인 사람이 회복과 공격을 함께 받으면 버틴다
    Attack,
}
