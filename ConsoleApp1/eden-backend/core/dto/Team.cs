namespace EdenBackend.Core.Dto;

/// <summary>
/// 라운드 안의 진영. 패킷에 그대로 실리므로 값은 명시한다.
/// 마피아만 마피아 팀, 의사·경찰·시민은 시민 팀이다.
/// 0 은 비워 둔다. (기본값 default(Team) 이 특정 팀으로 읽히지 않도록)
/// 팀이 없음(직업 배정 전)은 Team? 의 null 로 나타낸다.
/// </summary>
public enum Team : byte
{
    Mafia = 1,
    Citizen = 2,
}
