using System.Collections.Concurrent;

namespace EdenBackend.Core.Sockets;

/// <summary>
/// 패킷 처리 큐. 생산자는 여러 I/O 스레드, 소비자는 소켓 매니저 스레드 하나.
/// ConcurrentQueue 에는 대기 기능이 없으므로 SemaphoreSlim 으로 신호를 준다.
/// 비어 있으면 소비 스레드는 CPU 를 쓰지 않고 잠든다.
/// </summary>
public sealed class PacketQueue
{
    private readonly ConcurrentQueue<NetEvent> _queue = new();
    private readonly SemaphoreSlim _signal = new(0, int.MaxValue);

    public int Count => _queue.Count;

    public void Enqueue(NetEvent ev)
    {
        _queue.Enqueue(ev);
        _signal.Release();
    }

    /// <summary>
    /// 이벤트가 들어올 때까지 대기한 뒤 하나 꺼낸다. 취소 시 OperationCanceledException.
    /// </summary>
    public NetEvent WaitAndDequeue(CancellationToken ct)
    {
        _signal.Wait(ct);
        // Release 횟수 == Enqueue 횟수이므로 Wait 를 통과하면 항목이 반드시 있다.
        if (!_queue.TryDequeue(out var ev))
            throw new InvalidOperationException("PacketQueue signal/item count mismatch");
        return ev;
    }
}
