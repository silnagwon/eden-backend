namespace EdenBackend.Core.Dto;

/// <summary>
/// 서브 퀘스트 종류. 패킷에 그대로 실리므로 값은 명시한다. (중간에 추가해도 기존 값이 밀리지 않도록)
/// </summary>
public enum QuestType : byte
{
    None = 0,
    UseAttackCard = 1,   // 공격 카드 3회 이상 사용
    UseHealCard = 2,     // 회복 카드 3회 이상 사용
    NoNightSubmit = 3,   // 밤에 카드를 한 번도 제출하지 않음
    StealSuccess = 4,    // 약탈 2회 성공 (카드 시스템 이후 구현)
    TargetFaint = 5,     // 특정 플레이어(랜덤, 본인 제외)가 기절한다
    NeverFaint = 6,      // 한 번도 기절하지 않고 라운드 종료
    FirstFaint = 7,      // 가장 먼저 기절당한다
}
