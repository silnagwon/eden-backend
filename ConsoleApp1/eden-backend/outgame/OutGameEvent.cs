using EdenBackend.Core.Dto.Response;
using EdenBackend.Core.Sockets;
using EdenBackend.InGame;
using EdenBackend.Players;

namespace EdenBackend.OutGame;

/// <summary>OutGame 이벤트 큐 항목.</summary>
public abstract record OutGameEvent
{
    private OutGameEvent() { }

    // ---- 플레이어 → OutGame ----

    /// <summary>소켓 접속.</summary>
    public sealed record PlayerConnected(Player Player) : OutGameEvent;

    // 연결 중단 직전의 방 생성/나가기 요청을 처리한 뒤 현재 방 번호를 돌려준다.
    public sealed record SessionOpened(Player Player, Session Connection, byte[] Ticket) : OutGameEvent;

    /// <summary>소켓 종료. 이 플레이어의 마지막 이벤트.</summary>
    public sealed record PlayerDisconnected(Player Player) : OutGameEvent;

    /// <summary>target = OutGame 패킷 수신.</summary>
    public sealed record PlayerPacket(Player Player, IPacket Packet) : OutGameEvent;

    // ---- 방 액터 → OutGame ----

    /// <summary>참가 거절. JoinId 가 지금 참가와 같으면, OutGame 이 미리 걸어 둔 player.Room 을 해제한다.</summary>
    public sealed record JoinRejected(Player Player, uint JoinId) : OutGameEvent;

    /// <summary>방이 멤버를 내보냄 (강퇴). JoinId 가 지금 참가와 같으면 player.Room 을 해제한다.</summary>
    public sealed record MemberRemoved(Player Player, uint JoinId) : OutGameEvent;

    /// <summary>방 목록에 보여 줄 요약이 바뀜.</summary>
    public sealed record RoomSummaryChanged(Room Room, RoomSummary Summary) : OutGameEvent;

    /// <summary>방이 닫힘 (제거 / 빈 방). 남은 멤버의 player.Room 을 해제하고 목록에서 뺀다.</summary>
    public sealed record RoomClosed(Room Room, IReadOnlyList<Player> Members) : OutGameEvent;

    // ---- 서버 → OutGame ----

    /// <summary>정리 모드 시작. 게임 중이 아닌 플레이어를 내보내고, 모두 나가면 OnDrained 를 한 번 부른다.</summary>
    public sealed record DrainRequested(Action OnDrained) : OutGameEvent;
}
