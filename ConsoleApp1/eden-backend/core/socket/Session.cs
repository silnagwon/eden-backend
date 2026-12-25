using System.Buffers;
using System.IO.Pipelines;
using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Core.Dto.Response;

namespace EdenBackend.Core.Sockets;

/// <summary>
/// 클라이언트 연결 하나.
///
/// 수신: Socket → PipeReader(zero-byte read) → 프레이밍 → MemoryPack 역직렬화 → PacketQueue
///   - zero-byte read: 데이터가 실제로 도착하기 전에는 버퍼를 빌리지 않는다.
///     대부분이 유휴 상태인 수만 개 세션에서 메모리를 크게 줄여 준다.
/// 송신: Send() → 세션별 Channel → 송신 루프가 모아서 SendAsync
///
/// 이벤트 순서 보장을 위해 Connected / Received / Disconnected 는 모두
/// RunAsync 흐름 안에서만 enqueue 한다. Close() 는 어느 스레드에서 호출해도 되며,
/// 소켓을 끊어 수신 루프를 끝내는 역할만 한다.
/// </summary>
public sealed class Session
{
    private readonly Socket _socket;
    private readonly ServerOptions _options;
    private readonly PacketRegistry _registry;
    private readonly PacketQueue _queue;
    private readonly Action<Session> _onClosed;

    private readonly Channel<byte[]> _sendChannel =
        Channel.CreateUnbounded<byte[]>(new UnboundedChannelOptions { SingleReader = true });

    // 취소만 하고 Dispose 하지 않는다. (다른 스레드의 Close 와 Dispose 가 경합하지 않도록)
    private readonly CancellationTokenSource _cts = new();

    private long _pendingSendBytes;
    private int _closed;
    private volatile string? _closeAfterSendReason; // null 이 아니면 남은 패킷을 보낸 뒤 끊는 중

    // 수신 루프가 쓰고 SocketManager 의 하트비트 검사가 읽는다.
    private long _lastReceivedAt = Environment.TickCount64;
    private volatile bool _usesHeartbeat;

    public long Id { get; }
    public EndPoint? RemoteEndPoint { get; }
    public bool IsConnected => Volatile.Read(ref _closed) == 0;

    /// <summary>연결이 끊긴 이유. Disconnected 이벤트 시점에 채워져 있다.</summary>
    public string? CloseReason { get; private set; }

    /// <summary>
    /// 로직 쪽에서 세션에 붙일 데이터 (예: Player). 소켓 계층은 건드리지 않는다.
    /// </summary>
    public object? UserData { get; set; }

    internal Session(long id, Socket socket, ServerOptions options, PacketRegistry registry,
        PacketQueue queue, Action<Session> onClosed)
    {
        Id = id;
        _socket = socket;
        _options = options;
        _registry = registry;
        _queue = queue;
        _onClosed = onClosed;
        RemoteEndPoint = socket.RemoteEndPoint;
    }

    internal async Task RunAsync()
    {
        _queue.Enqueue(NetEvent.Connected(this));
        Task sendTask = SendLoopAsync();
        string reason = "remote closed";

        try
        {
            await ReceiveLoopAsync().ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            reason = "closed by server";
        }
        catch (InvalidDataException ex)
        {
            reason = $"protocol error: {ex.Message}";
        }
        catch (MemoryPack.MemoryPackSerializationException ex)
        {
            reason = $"deserialize error: {ex.Message}";
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            reason = $"socket error: {ex.Message}";
        }
        catch (Exception ex)
        {
            reason = $"unexpected error: {ex}";
        }
        finally
        {
            Close(reason);
            // 송신 루프를 기다리기 전에 소켓을 먼저 닫는다. 상대가 데이터를 읽지 않으면 SendAsync 는
            // Shutdown 만으로 풀리지 않아, 순서를 바꾸면 여기서 멈추고 Disconnected 가 나가지 않는다.
            _socket.Dispose();
            try { await sendTask.ConfigureAwait(false); } catch { /* SendLoop 내부에서 처리됨 */ }

            _onClosed(this);
            // 이 세션의 마지막 이벤트. 이후로 이 세션의 Received 는 절대 들어오지 않는다.
            _queue.Enqueue(NetEvent.Disconnected(this));
        }
    }

    private async Task ReceiveLoopAsync()
    {
        var stream = new NetworkStream(_socket, ownsSocket: false);
        var reader = PipeReader.Create(stream, new StreamPipeReaderOptions(
            bufferSize: 4096,
            minimumReadSize: 1024,
            leaveOpen: true,
            useZeroByteReads: true));

        try
        {
            CancellationToken ct = _cts.Token;
            var limiter = new RequestLimiter(_options, Environment.TickCount64);
            bool dropLogged = false;
            while (true)
            {
                ReadResult result = await reader.ReadAsync(ct).ConfigureAwait(false);
                ReadOnlySequence<byte> buffer = result.Buffer;
                long now = Environment.TickCount64;
                Volatile.Write(ref _lastReceivedAt, now);

                try
                {
                    while (PacketHeader.TryReadFrame(ref buffer, _options.MaxPacketSize,
                               out ushort id, out PacketTarget target, out var body))
                    {
                        // 버릴 패킷에 역직렬화 비용을 쓰지 않도록 먼저 검사한다.
                        switch (limiter.Check(now))
                        {
                            case RequestLimitResult.Drop:
                                if (!dropLogged)
                                    Console.WriteLine($"[Session] {Id} exceeded request limit, dropping packets");
                                dropLogged = true; // 로그가 넘치지 않도록 세션당 한 번만 남긴다
                                continue;

                            case RequestLimitResult.Disconnect:
                                Console.WriteLine($"[Session] {Id} closed: too many requests");
                                Close("too many requests");
                                return;
                        }

                        // 미등록 id / target 불일치는 InvalidDataException → 연결 종료
                        IPacket packet = _registry.Deserialize(id, target, body);
                        if (packet is HeartbeatRequest)
                        {
                            _usesHeartbeat = true;
                            Send(new HeartbeatResponse());
                            continue;
                        }

                        _queue.Enqueue(NetEvent.Received(this, target, packet));
                    }
                }
                finally
                {
                    // 소비한 위치까지 반환하고, 남은 조각(미완성 패킷)은 다음 수신과 합쳐진다.
                    reader.AdvanceTo(buffer.Start, buffer.End);
                }

                if (result.IsCompleted || result.IsCanceled)
                    return;
            }
        }
        finally
        {
            await reader.CompleteAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// 하트비트를 보내던 클라가 HeartbeatTimeout 동안 아무것도 보내지 않았는지. 하트비트가 아닌 데이터도 생존으로 본다.
    /// </summary>
    internal bool IsHeartbeatExpired(long now) =>
        _usesHeartbeat && now - Volatile.Read(ref _lastReceivedAt) > _options.HeartbeatTimeout.TotalMilliseconds;

    /// <summary>
    /// 패킷 전송. 어느 스레드에서 호출해도 된다. 연결이 끊겼거나 송신 대기열 초과 시 false.
    /// </summary>
    public bool Send(IPacket packet) => SendFrame(_registry.Serialize(packet));

    /// <summary>
    /// PacketRegistry.Serialize 로 미리 만든 프레임을 전송한다. (브로드캐스트용)
    /// 프레임 배열은 송신 완료 전까지 참조되므로 호출자가 수정하면 안 된다.
    /// </summary>
    public bool SendFrame(byte[] frame)
    {
        if (!IsConnected)
            return false;

        long pending = Interlocked.Add(ref _pendingSendBytes, frame.Length);
        if (pending > _options.MaxPendingSendBytes)
        {
            Close($"send queue overflow ({pending} bytes)");
            return false;
        }

        return _sendChannel.Writer.TryWrite(frame);
    }

    private async Task SendLoopAsync()
    {
        const int maxBatch = 64;
        var reader = _sendChannel.Reader;
        var batch = new List<ArraySegment<byte>>(maxBatch);

        try
        {
            while (await reader.WaitToReadAsync(_cts.Token).ConfigureAwait(false))
            {
                long bytes = 0;
                while (batch.Count < maxBatch && reader.TryRead(out byte[]? frame))
                {
                    batch.Add(frame);
                    bytes += frame.Length;
                }

                int sent = await _socket.SendAsync(batch, SocketFlags.None).ConfigureAwait(false);
                batch.Clear();

                if (sent != bytes)
                {
                    Close($"partial send ({sent}/{bytes})");
                    return;
                }

                Interlocked.Add(ref _pendingSendBytes, -bytes);
            }

            // 채널이 닫혔고 남은 패킷도 모두 보냈다. Close 로 닫힌 경우라면 아래 호출은 아무 일도 하지 않는다.
            if (_closeAfterSendReason is { } reason)
                Close(reason);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
        {
            Close($"send error: {ex.Message}");
        }
    }

    /// <summary>
    /// 이미 Send 한 패킷을 모두 보낸 뒤 연결을 끊는다. 이후의 Send 는 false. 어느 스레드에서 호출해도 된다.
    /// CloseFlushTimeout 안에 다 보내지 못하면 남은 패킷을 버리고 끊는다.
    /// </summary>
    public void CloseAfterSend(string reason)
    {
        if (Interlocked.CompareExchange(ref _closeAfterSendReason, reason, null) != null)
            return;

        _sendChannel.Writer.TryComplete(); // 송신 루프가 남은 것을 보내고 Close 를 부른다
        _ = CloseAfterFlushTimeoutAsync(reason);
    }

    private async Task CloseAfterFlushTimeoutAsync(string reason)
    {
        try
        {
            await Task.Delay(_options.CloseFlushTimeout, _cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return; // 다 보냈거나 다른 이유로 먼저 닫힘
        }

        Close($"{reason} (send timeout)");
    }

    /// <summary>
    /// 연결 종료 요청. 아직 보내지 못한 패킷은 버린다. (보내고 끊으려면 <see cref="CloseAfterSend" />)
    /// 여러 번/여러 스레드에서 호출해도 안전하다.
    /// 실제 정리와 Disconnected 이벤트는 RunAsync 쪽에서 처리된다.
    /// </summary>
    public void Close(string reason = "closed by server")
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0)
            return;

        CloseReason = reason;
        _sendChannel.Writer.TryComplete();
        _cts.Cancel();

        try { _socket.Shutdown(SocketShutdown.Both); }
        catch { /* 이미 끊긴 소켓 */ }
    }
}
