using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace EdenBackend.Core.Sockets;

/// <summary>
/// 리스너, 세션 목록, 패킷 처리 큐를 소유한다.
///
///   [IOCP 스레드들]  accept / 수신 / 역직렬화 → PacketQueue.Enqueue
///   [SocketManager 스레드]  PacketQueue 에서 꺼내서 → INetEventHandler (각 로직 큐로 넘기는 지점)
///   [스레드풀, 1초마다]  하트비트가 끊긴 세션을 찾아 Close
/// </summary>
public sealed class SocketManager : IDisposable
{
    private static readonly TimeSpan HeartbeatCheckInterval = TimeSpan.FromSeconds(1);
    private const int SolSocket = 1;    // 리눅스 SOL_SOCKET
    private const int SoReusePort = 15; // 리눅스 SO_REUSEPORT (.NET 에 이름이 없어 값으로 건다)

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

        if (options.HeartbeatTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(options), "HeartbeatTimeout must be positive");
        if (options.MaxRequestsPerSecond <= 0 || options.RequestBurst <= 0 || options.RequestFloodLimit < options.RequestBurst)
            throw new ArgumentOutOfRangeException(nameof(options),
                "MaxRequestsPerSecond and RequestBurst must be positive, and RequestFloodLimit must be >= RequestBurst");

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
        if (_options.ReusePort && OperatingSystem.IsLinux())
            listener.SetRawSocketOption(SolSocket, SoReusePort, BitConverter.GetBytes(1)); // Bind 전에 걸어야 한다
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
        _ = HeartbeatLoopAsync(_cts.Token);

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
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.OperationAborted)
            {
                break; // StopAccepting 으로 리스너를 닫았다
            }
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

            try
            {
                ConfigureClient(client);
            }
            catch (SocketException ex)
            {
                // accept 직후 이미 끊긴 소켓. 여기서 예외가 새면 accept 루프가 멈춘다.
                Console.WriteLine($"[SocketManager] socket option error: {ex.SocketErrorCode}");
                client.Dispose();
                continue;
            }

            var session = new Session(Interlocked.Increment(ref _nextSessionId), client,
                _options, _registry, _queue, OnSessionClosed);
            _sessions[session.Id] = session;

            // RunAsync 는 내부에서 모든 예외를 처리하므로 관찰하지 않아도 된다.
            _ = session.RunAsync();
        }
    }

    private void ConfigureClient(Socket client)
    {
        client.NoDelay = _options.NoDelay;
        client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
        client.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveTime, _options.KeepAliveTime);
        client.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveInterval, _options.KeepAliveInterval);
        client.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveRetryCount, _options.KeepAliveRetryCount);
    }

    /// <summary>
    /// 하트비트가 끊긴 세션을 닫는다. 이후 정리는 일반 접속 종료와 같다. (Disconnected → 방 퇴장)
    /// </summary>
    private async Task HeartbeatLoopAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(HeartbeatCheckInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                long now = Environment.TickCount64;
                foreach (var (_, session) in _sessions) // Values 는 매번 전체를 복사하므로 직접 순회한다
                {
                    if (!session.IsConnected || !session.IsHeartbeatExpired(now))
                        continue;

                    Console.WriteLine($"[SocketManager] session {session.Id} heartbeat timeout");
                    session.Close("heartbeat timeout");
                }
            }
        }
        catch (OperationCanceledException)
        {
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

    /// <summary>
    /// 새 접속을 그만 받는다. 이미 연결된 세션은 그대로 둔다. (정리 모드)
    /// 같은 포트를 연 새 버전이 있으면 이후 접속은 모두 그쪽으로 간다.
    /// </summary>
    public void StopAccepting()
    {
        _listener?.Dispose(); // accept 루프는 ObjectDisposedException 으로 끝난다
        Console.WriteLine("[SocketManager] stopped accepting new connections");
    }

    public void Stop()
    {
        if (_cts.IsCancellationRequested)
            return;

        _cts.Cancel();
        _listener?.Dispose();
        try { _acceptTask?.Wait(ServerOptions.ShutdownTimeout); } catch { }

        foreach (var session in _sessions.Values)
            session.Close("server shutdown");

        _consumerThread?.Join(ServerOptions.ShutdownTimeout);
        Console.WriteLine("[SocketManager] stopped");
    }

    public void Dispose() => Stop();
}
