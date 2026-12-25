using EdenBackend.Players;

namespace EdenBackend.OutGame;

/// <summary>
/// 정리 모드 (무중단 배포용). 새 버전이 같은 포트로 뜬 뒤 옛 버전이 들어가는 상태다.
///   - 게임 중이 아닌 플레이어(로비, 대기실)는 연결을 끊는다. 다시 접속하면 새 버전으로 간다.
///   - 게임 중인 플레이어는 게임이 끝날 때까지 둔다. 게임이 끝나 대기실로 돌아오면 그때 끊는다.
///   - 플레이어가 모두 나가면 OnDrained 를 한 번 부른다. (Program 이 프로세스를 끝낸다)
/// 아래 상태는 모두 OutGame 스레드 전용이다.
/// </summary>
public sealed partial class OutGameWorld
{
    private Action? _onDrained;                                // null 이면 정리 모드가 아님
    private bool _drainedNotified;
    private readonly HashSet<uint> _drainClosedPlayerIds = new(); // 이미 끊은 플레이어 (CloseAfterSend 를 한 번만 부르려고)

    /// <summary>정리 모드를 시작한다. 어느 스레드에서 호출해도 된다.</summary>
    public void BeginDrain(Action onDrained) => Post(new OutGameEvent.DrainRequested(onDrained));

    private void OnDrainRequested(Action onDrained)
    {
        if (_onDrained != null)
            return; // 이미 정리 모드

        _onDrained = onDrained;
        Console.WriteLine($"[OutGame] draining: {_players.Count} players, {_rooms.Count} rooms");
    }

    private void CheckDrain()
    {
        if (_onDrained == null || _drainedNotified)
            return;

        foreach (var player in _players.Values)
        {
            if (IsInPlayingGame(player) || !_drainClosedPlayerIds.Add(player.Id))
                continue;

            // 끊긴 뒤의 정리(방 퇴장, 목록에서 제거)는 일반 접속 종료와 같다. (PlayerDisconnected)
            // 방금 끝난 게임의 결과가 아직 전송 중일 수 있으므로, 남은 패킷을 보낸 뒤 끊는다.
            player.Session.CloseAfterSend("server draining");
        }

        if (_players.Count > 0)
            return;

        _drainedNotified = true;
        Console.WriteLine("[OutGame] drained: no players left");
        _onDrained();
    }

    private bool IsInPlayingGame(Player player) =>
        player.Room is { } room
        && _rooms.TryGetValue(room.Id, out var entry)
        && entry.Room == room
        && entry.Summary.isPlaying;
}
