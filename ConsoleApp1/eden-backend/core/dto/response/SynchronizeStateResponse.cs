using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Sockets;
using EdenBackend.InGame;
using MemoryPack;

namespace EdenBackend.Core.Dto.Response;

/// <summary>
/// <i>Ingame</i>
/// 상태 재동기화 결과. 요청한 본인에게만 보낸다. 멤버 / 방장 등 방 정보는 바로 앞에 RoomStateNotification 으로 간다.
/// 변경분이 아니라 현재 상태 전체이므로, 클라는 가지고 있던 게임 상태를 버리고 이 값으로 바꾸면 된다.
/// </summary>
[MemoryPackable]
public partial class SynchronizeStateResponse : IPacket
{
    public required Result result;
    public required GameState? game; // 게임 중이 아니면(대기실, 이미 끝남) null
}

/// <summary>페이즈. 패킷에 그대로 실리므로 값은 명시한다.</summary>
public enum GamePhase : byte
{
    None = 0,
    Morning = 1,
    Night = 2,
}

/// <summary>진행 중인 게임의 현재 상태. me 외에는 전원에게 공개된 정보만 담는다.</summary>
[MemoryPackable]
public partial class GameState
{
    public required uint round; // 라운드 (1부터)
    public required uint cycle; // 라운드 안의 아침-밤 사이클 (1 ~ 3)
    public required GamePhase phase;
    public required uint secondsLeft;           // 아침이면 지금 턴, 밤이면 밤의 남은 시간 (초). pendingAttack 이 있으면 멈춰 있다
    public required uint turnPlayerId;          // 지금 턴인 플레이어. 아침이 아니면 0
    public required uint[] turnOrder;           // 이번 아침 턴 순서 (지금 기절했거나 나간 사람 제외). 아침이 아니면 빈 배열
    public required PendingAttackState? pendingAttack; // 대상의 방어를 기다리는 아침 공격. 없으면 null
    public required PlayerHp[] hps;             // 게임에 남은 전원의 체력
    public required PlayerScore[] scores;       // 게임에 남은 전원의 누적 점수 (지난 라운드까지)
    public required MyState? me;                // 본인만 아는 정보. 참가자가 아니면 null
}

/// <summary>대상의 방어를 기다리는 아침 공격. 대상이 본인이면 AttackGuardGuideNotification 을 받은 것과 같다.</summary>
[MemoryPackable]
public partial class PendingAttackState
{
    public required uint attackerId;
    public required uint targetPlayerId;
    public required uint secondsLeft; // 방어할 수 있는 남은 시간 (초)
}

/// <summary>요청한 본인의 비공개 정보.</summary>
[MemoryPackable]
public partial class MyState
{
    public required PlayerJob job;
    public required uint[] mafiaPlayerIds;   // 본인이 마피아면 본인 포함 마피아 전원, 아니면 빈 배열
    public required HandCard[] cards;        // 손패 전체
    public required uint discardCount;       // 턴을 끝내려면 버려야 하는 장수. 버리기를 요구받은 상태가 아니면 0
    public required bool nightSubmitted;     // 이번 밤에 행동을 마쳤는지 (카드 제출 / 미제출 선언 / 경찰 조사)
    public required QuestType questType;     // 이번 라운드 서브 퀘스트. 없으면 None
    public required uint questTargetPlayerId; // 대상이 있는 퀘스트만. 없으면 0
    public required bool questCompleted;
    public uint questBonusScore;
}
