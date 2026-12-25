using EdenBackend.Core.Dto.Response;
using EdenBackend.Core.Sockets;
using EdenBackend.Core.Utils;
using EdenBackend.InGame;
using EdenBackend.InGame.Utils;
using EdenBackend.Players;

namespace EdenBackend.OutGame;

/// <summary>
/// 로비. 플레이어 목록과 방 목록을 들고, 전용 스레드 하나에서 OutGame 이벤트 큐를 처리한다.
/// 방 안의 상태(멤버, 방장, 준비, 게임)는 각 방 액터가 가진다. OutGame 은 방 소속(player.Room)과 목록만 관리한다.
/// 아래 상태는 모두 OutGame 스레드 전용이라 lock 이 없다. 외부에서는 Post 로만 접근한다.
///
/// 패킷별 처리는 logics/OutGameWorld.Lobby.cs
/// </summary>
public sealed partial class OutGameWorld(RoomTimer roomTimer) : IDisposable
{
    private readonly BlockingEventQueue<OutGameEvent> _queue = new();
    private readonly CancellationTokenSource _cts = new();
    private Thread? _thread;
    
    // 방 별 틱 로직을 위한 roomTimer
    private readonly RoomTimer _roomTimer = roomTimer;

    // ---- OutGame 스레드 전용 ----
    private readonly Dictionary<uint, Player> _players = new();
    private readonly SortedDictionary<uint, RoomEntry> _rooms = new(); // 방 목록을 id 순으로
    private uint _nextRoomId;

    /// <summary>방 목록 항목. Summary 는 방 액터가 상태가 바뀔 때마다 보내 주는 사본이다.</summary>
    private sealed class RoomEntry(Room room, RoomSummary summary)
    {
        public Room Room { get; } = room;
        public RoomSummary Summary { get; set; } = summary;
    }

    public int PendingEventCount => _queue.Count;

    /// <summary>어느 스레드에서 호출해도 된다.</summary>
    public void Post(OutGameEvent ev) => _queue.Enqueue(ev);

    public void Start()
    {
        if (_thread != null)
            throw new InvalidOperationException("already started");

        _thread = new Thread(Run)
        {
            Name = "OutGame",
            IsBackground = true,
        };
        _thread.Start();
    }

    private void Run()
    {
        CancellationToken ct = _cts.Token;
        while (true)
        {
            OutGameEvent ev;
            try
            {
                ev = _queue.WaitAndDequeue(ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try
            {
                Handle(ev);
            }
            catch (Exception ex)
            {
                // 이벤트 하나의 처리 실패가 OutGame 스레드를 죽이지 않도록 한다.
                Console.WriteLine($"[OutGame] {ev.GetType().Name} failed: {ex}");
            }
        }
    }

    private void Handle(OutGameEvent ev)
    {
        switch (ev)
        {
            case OutGameEvent.PlayerConnected e:
                _players[e.Player.Id] = e.Player;
                break;

            case OutGameEvent.SessionOpened e:
                e.Connection.Send(new ResumeSessionResponse
                {
                    result = EdenBackend.Core.Dto.Result.Ok,
                    playerId = e.Player.Id,
                    roomId = e.Player.Room?.Id ?? 0,
                    ticket = e.Ticket
                });
                break;

            case OutGameEvent.PlayerDisconnected e:
                OnPlayerDisconnected(e.Player);
                break;

            case OutGameEvent.PlayerPacket e:
                HandlePacket(e.Player, e.Packet);
                break;

            case OutGameEvent.JoinRejected e:
                ClearRoomIfSameJoin(e.Player, e.JoinId);
                break;

            case OutGameEvent.MemberRemoved e:
                ClearRoomIfSameJoin(e.Player, e.JoinId);
                break;

            case OutGameEvent.RoomSummaryChanged e:
                OnRoomSummaryChanged(e.Room, e.Summary);
                break;

            case OutGameEvent.RoomClosed e:
                OnRoomClosed(e.Room, e.Members);
                break;

            case OutGameEvent.DrainRequested e:
                OnDrainRequested(e.OnDrained);
                break;
        }

        // 정리 모드면 이벤트마다 다시 본다. (게임이 끝나 방 요약이 바뀌거나, 플레이어가 나갔을 수 있다)
        CheckDrain(); // logics/OutGameWorld.Drain.cs
    }

    public void Stop()
    {
        if (_cts.IsCancellationRequested)
            return;

        _cts.Cancel();
        _thread?.Join(ServerOptions.ShutdownTimeout);
    }

    public void Dispose() => Stop();
}
