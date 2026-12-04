using System.Collections.Concurrent;

namespace EdenBackend.Core.Utils;

/// <summary>
/// 다중 생산자 / 단일 소비자 이벤트 큐.
/// ConcurrentQueue 에는 대기 기능이 없으므로 SemaphoreSlim 으로 신호를 준다.
/// 비어 있으면 소비 스레드는 CPU 를 쓰지 않고 잠든다.
/// </summary>
public class BlockingEventQueue<T>
{
    private readonly ConcurrentQueue<T> _queue = new();
    private readonly SemaphoreSlim _signal = new(0, int.MaxValue);

    public int Count => _queue.Count;

    public void Enqueue(T item)
    {
        _queue.Enqueue(item);
        _signal.Release();
    }

    /// <summary>
    /// 항목이 들어올 때까지 대기한 뒤 하나 꺼낸다. 취소 시 OperationCanceledException.
    /// </summary>
    public T WaitAndDequeue(CancellationToken ct)
    {
        _signal.Wait(ct);
        // Release 횟수 == Enqueue 횟수이므로 Wait 를 통과하면 항목이 반드시 있다.
        if (!_queue.TryDequeue(out var item))
            throw new InvalidOperationException("BlockingEventQueue signal/item count mismatch");
        return item;
    }
}
