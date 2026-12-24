using System.Collections.Concurrent;
using EdenBackend.Core.Sockets;

namespace EdenBackend.InGame.Utils;


public sealed class RoomTimer : IDisposable
{
    private const int TickMs = 1000;

    private readonly ConcurrentDictionary<uint, Room> _rooms = new();
    private readonly CancellationTokenSource _cts = new();
    private Thread? _thread;

    private readonly RoomEvent.Tick _tick = new();

    public int RoomCount => _rooms.Count;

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

        while (!ct.WaitHandle.WaitOne(TickMs))
        {
            foreach (var room in _rooms.Values)
            {
                if (!room.Closed)
                {
                    room.Post(_tick);
                }
            }
        }
    }

    public void Register(Room room)
    {
        _rooms.TryAdd(room.Id, room);
    }

    /// <summary>방이 닫히면 OutGame 이 호출한다.</summary>
    public void Unregister(Room room)
    {
        _rooms.TryRemove(new KeyValuePair<uint, Room>(room.Id, room));
    }

    public void Stop()
    {
        if (_cts.IsCancellationRequested)
        {
            return;
        }

        _cts.Cancel();
        _thread?.Join(ServerOptions.ShutdownTimeout);
    }

    public void Dispose() => Stop();
}
