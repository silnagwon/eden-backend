namespace EdenBackend.Card;

/// <summary>카드를 누구에게 쓸 수 있는지.</summary>
public enum CardTarget
{
    None,          // 대상 없음. 요청에 대상이 들어 있어도 무시한다
    OtherStanding, // 서 있는 다른 플레이어
    AnyStanding,   // 서 있는 플레이어 (자신 포함)
}
