using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace EdenBackend.Core.Sockets;

/// <summary>
/// 리스너, 세션 목록, 패킷 처리 큐를 소유한다.
///
///   [IOCP 스레드들]  accept / 수신 / 역직렬화 → PacketQueue.Enqueue
///   [SocketManager 스레드]  PacketQueue 에서 꺼내서 → INetEventHandler (각 로직 큐로 넘기는 지점)
/// </summary>
public sealed class SocketManager : IDisposable
{
    private readonly ServerOptions _options;
    private readonly PacketRegistry _registry;
    private readonly INetEventHandler _handler;
    private readonly PacketQueue _queue = new();
    private readonly ConcurrentDictionary<long, Session> _sessions = new();
    private readonly CancellationTokenSource _cts = new();

    private Socket? _listener;
    private Task? _acceptTask;
    private Thread? _consumerThread;
    private long _nextSessionId;

    public SocketManager(ServerOptions options, PacketRegistry registry, INetEventHandler handler)
    {
        if (options.MaxPacketSize is < PacketHeader.Size or > ushort.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(options), $"MaxPacketSize must be {PacketHeader.Size}..65535");

        _options = options;
        _registry = registry;
        _handler = handler;
    }

    public int SessionCount => _sessions.Count;
    public int PendingEventCount => _queue.Count;

    public bool TryGetSession(long id, out Session? session) => _sessions.TryGetValue(id, out session);

    public void Start()
    {
        if (_listener != null)
            throw new InvalidOperationException("already started");

        _registry.Freeze();

        var listener = new Socket(AddressFamily.InterNetworkV6, SocketType.Stream, ProtocolType.Tcp);
        listener.DualMode = true; // IPv4 / IPv6 동시 수용
        listener.Bind(new IPEndPoint(IPAddress.IPv6Any, _options.Port));
        listener.Listen(_options.Backlog);
        _listener = listener;

        _consumerThread = new Thread(ConsumeLoop)
        {
            Name = "SocketManager",
            IsBackground = true,
        };
        _consumerThread.Start();

        _acceptTask = AcceptLoopAsync(_cts.Token);

        Console.WriteLine($"[SocketManager] listening on :{_options.Port} (max {_options.MaxSessions} sessions)");
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            Socket client;
            try
            {
                client = await _listener!.AcceptAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException ex)
            {
                // 핸드셰이크 도중 끊긴 연결 등 일시적 오류. 리스너는 계속 돈다.
                Console.WriteLine($"[SocketManager] accept error: {ex.SocketErrorCode}");
                continue;
            }

            if (_sessions.Count >= _options.MaxSessions)
            {
                client.Dispose();
                continue;
            }

            client.NoDelay = _options.NoDelay;

            var session = new Session(Interlocked.Increment(ref _nextSessionId), client,
                _options, _registry, _queue, OnSessionClosed);
            _sessions[session.Id] = session;

            // RunAsync 는 내부에서 모든 예외를 처리하므로 관찰하지 않아도 된다.
            _ = session.RunAsync();
        }
    }

    private void OnSessionClosed(Session session) => _sessions.TryRemove(session.Id, out _);

    /// <summary>
    /// 소켓 매니저 전용 스레드. 패킷 처리 큐를 비우며 이벤트를 넘긴다.
    /// </summary>
    private void ConsumeLoop()
    {
        CancellationToken ct = _cts.Token;
        while (true)
        {
            NetEvent ev;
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
                Dispatch(ev);
            }
            catch (Exception ex)
            {
                // 이벤트 하나의 처리 실패가 소비 스레드를 죽이지 않도록 한다.
                Console.WriteLine($"[SocketManager] dispatch error (session {ev.Session.Id}): {ex}");
            }
        }
    }

    /// <summary>
    /// 큐에서 꺼낸 이벤트를 핸들러(플레이어 계층)로 넘긴다.
    /// </summary>
    private void Dispatch(in NetEvent ev)
    {
        switch (ev.Type)
        {
            case NetEventType.Connected:
                _handler.OnConnected(ev.Session);
                break;

            case NetEventType.Received:
                _handler.OnReceived(ev.Session, ev.Target, ev.Packet!);
                break;

            case NetEventType.Disconnected:
                _handler.OnDisconnected(ev.Session);
                break;
        }
    }

    /// <summary>접속 중인 모든 세션에 전송. 직렬화는 한 번만 한다.</summary>
    public void Broadcast(IPacket packet)
    {
        byte[] frame = _registry.Serialize(packet);
        foreach (var session in _sessions.Values)
            session.SendFrame(frame);
    }

    public void Stop()
    {
        if (_cts.IsCancellationRequested)
            return;

        _cts.Cancel();
        _listener?.Dispose();
        try { _acceptTask?.Wait(TimeSpan.FromSeconds(5)); } catch { }

        foreach (var session in _sessions.Values)
            session.Close("server shutdown");

        _consumerThread?.Join(TimeSpan.FromSeconds(5));
        Console.WriteLine("[SocketManager] stopped");
    }

    public void Dispose() => Stop();
}
