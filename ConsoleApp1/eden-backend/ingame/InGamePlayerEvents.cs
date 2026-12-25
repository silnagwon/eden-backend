namespace EdenBackend.InGame;

// InGamePlayer 가 발생시키는 이벤트의 인자.
// 값 하나라도 구조체로 감싸 둔다. 나중에 필드를 추가해도 구독자 시그니처가 바뀌지 않도록.

/// <summary>카드를 사용함. 한 요청에 여러 장이면 장마다 한 번.</summary>
public readonly record struct CardEventArgs(uint CardInstanceId);

/// <summary>공격 카드를 사용함. 방어로 막혀도 발생한다. (카드 1장 = 1회)</summary>
public readonly record struct AttackEventArgs(InGamePlayer Target);

/// <summary>회복 카드를 사용함. (카드 1장 = 1회, 대상은 자신 포함)</summary>
public readonly record struct HealEventArgs(InGamePlayer Target);

/// <summary>약탈에 성공함. (대상 손패에서 실제로 1장을 가져왔을 때만. 막히거나 빼앗을 카드가 없으면 발생하지 않는다)</summary>
public readonly record struct StealEventArgs(InGamePlayer Target);

/// <summary>피해를 받음.</summary>
public readonly record struct DamageEventArgs(InGamePlayer? Attacker, int Amount);

/// <summary>
/// 기절함. IsFirstInRound 는 이번 라운드 첫 기절 묶음인지.
/// (밤처럼 동시에 처리되는 기절은 묶음 전원이 true → 공동 달성)
/// </summary>
public readonly record struct FaintEventArgs(bool IsFirstInRound);

/// <summary>밤에 카드를 제출함. 카드를 내지 않음(UseNoCardNight)과 경찰 조사는 CardCount = 0.</summary>
public readonly record struct NightSubmitEventArgs(int CardCount);

/// <summary>채팅을 보냄.</summary>
public readonly record struct ChattingEventArgs(string Message);
