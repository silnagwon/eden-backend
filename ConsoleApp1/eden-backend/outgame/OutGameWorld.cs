using EdenBackend.Core.Utils;
using EdenBackend.InGame;
using EdenBackend.Players;

namespace EdenBackend.OutGame;

/// <summary>
/// 로비. 플레이어 목록과 방 목록을 들고, 전용 스레드 하나에서 OutGame 이벤트 큐를 처리한다.
/// 아래 상태는 모두 OutGame 스레드 전용이라 lock 이 없다. 외부에서는 Post 로만 접근한다.
///
/// 패킷별 처리는 logics/OutGameWorld.Lobby.cs
/// </summary>
public sealed partial class OutGameWorld : IDisposable
{
    private readonly BlockingEventQueue<OutGameEvent> _queue = new();
    private readonly CancellationTokenSource _cts = new();
    private Thread? _thread;

    // ---- OutGame 스레드 전용 ----
    private readonly Dictionary<uint, Player> _players = new();
    private readonly SortedDictionary<uint, Room> _rooms = new(); // 방 목록을 id 순으로 페이징
    private uint _nextRoomId;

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

            case OutGameEvent.PlayerDisconnected e:
                OnPlayerDisconnected(e.Player);
                break;

            case OutGameEvent.PlayerPacket e:
                HandlePacket(e.Player, e.Packet);
                break;

            case OutGameEvent.GameEnded e:
                OnGameEnded(e.Room);
                break;
        }
    }

    public void Stop()
    {
        if (_cts.IsCancellationRequested)
            return;

        _cts.Cancel();
        _thread?.Join(TimeSpan.FromSeconds(5));
    }

    public void Dispose() => Stop();
}
