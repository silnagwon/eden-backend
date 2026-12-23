using EdenBackend.Core.Dto;
using EdenBackend.Core.Sockets;
using EdenBackend.Players;

namespace EdenBackend.InGame;

/// <summary>
/// 방에 표시되는 플레이어 정보. Player 의 해당 값은 OutGame 스레드 소유라,
/// 방 액터는 이 스냅샷만 들고 쓴다. (바뀌면 OutGame 이 ProfileChanged 로 알려 줌)
/// </summary>
public readonly record struct MemberProfile(string Nickname, uint ColorId, uint FaceId, uint HatId);

/// <summary>방 이벤트 큐(액터 메일박스) 항목.</summary>
public abstract record RoomEvent
{
    private RoomEvent() { }

    /// <summary>OutGame → 방: 방이 생성됨. (방장은 생성자에서 이미 멤버)</summary>
    public sealed record Created : RoomEvent;

    /// <summary>OutGame → 방: 참가 시도. 비밀번호/정원/진행 여부는 방이 판단한다. JoinId 는 거절/강퇴를 알릴 때 돌려준다.</summary>
    public sealed record Join(Player Player, uint JoinId, MemberProfile Profile, string? Password) : RoomEvent;

    /// <summary>OutGame → 방: 퇴장 (자발적 / 접속 종료). Respond 면 ExitRoomResponse 를 보낸다.</summary>
    public sealed record Leave(Player Player, EliminateReason Reason, bool Respond) : RoomEvent;

    /// <summary>OutGame → 방: 닉네임 / 커스터마이징 변경.</summary>
    public sealed record ProfileChanged(Player Player, MemberProfile Profile) : RoomEvent;

    /// <summary>
    /// 플레이어 → 방: 방에서 처리할 패킷.
    ///   InGame 패킷 (게임 행동, 채팅, 동기화) : Player 가 직접 넣는다.
    ///   방 관련 OutGame 패킷 (준비, 시작, 강퇴, 제거) : OutGame 이 넘겨준다.
    /// </summary>
    public sealed record PlayerPacket(Player Player, IPacket Packet) : RoomEvent;

    /// <summary>
    /// 게임 루프 때마다 호출되는 이벤트.
    /// </summary>
    public sealed record Tick() : RoomEvent;

    /// <summary>
    /// 퀘스트 → 방: 퀘스트 달성. 모든 퀘스트가 이 형식을 공유한다.
    /// 라운드 종료 판정 중에도 빠지지 않도록 큐를 거치지 않고 방 액터 안에서 바로 처리된다. (IQuestContext.Complete)
    /// </summary>
    public sealed record QuestCompleted(QuestType Type, int BonusScore, InGamePlayer Player) : RoomEvent;
}
