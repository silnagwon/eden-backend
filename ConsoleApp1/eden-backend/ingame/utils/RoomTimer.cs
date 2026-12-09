namespace EdenBackend.InGame.Utils;

public sealed class RoomTimer : IDisposable
{
    private readonly SortedDictionary<uint, Room> _rooms = new();
    private readonly CancellationTokenSource _cts = new();
    private Thread? _thread;
    
    private RoomEvent.Tick tick = new RoomEvent.Tick();
    
    public void Start()
    {
        if (_thread != null)
        {
            throw new InvalidOperationException("already started");
        }
        
        _thread = new Thread(Run)
        {
            Name = "RoomTimer",
            IsBackground = true,
        };
        _thread.Start();
    }

    private void Run()
    {
        CancellationToken ct = _cts.Token;

        while (!ct.IsCancellationRequested)
        {
            foreach (var room in _rooms.Values)
            {
                if (!room.Closed)
                {
                    room.Post(tick);
                }
            }
            Thread.Sleep(1000);
        }
    }

    public void Register(Room room)
    {
        _rooms.TryAdd(room.Id, room);
    }

    public void Stop()
    {
        if (_cts.IsCancellationRequested)
        {
            return;
        }
        
        _cts.Cancel();
        _thread?.Join(TimeSpan.FromSeconds(5));
    }
    // tick
    
    public void Dispose() => Stop();
}