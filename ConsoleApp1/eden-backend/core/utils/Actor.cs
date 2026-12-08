using System.Collections.Concurrent;

namespace EdenBackend.Core.Utils;

/// <summary>
/// 스레드풀 위에서 도는 액터. 전용 스레드 없이 메일박스에 이벤트가 있을 때만 실행된다.
///
///  - 한 액터의 OnEvent 는 동시에 한 스레드에서만 실행된다. 액터 내부 상태에는 lock 이 필요 없다.
///    (실행마다 스레드는 바뀔 수 있다. ThreadLocal 에 의존하지 말 것)
///  - 한 번 실행에서 최대 MaxEventsPerRun 개만 처리하고 양보한다. (한 액터의 스레드 독점 방지)
///  - OnEvent 안에서 블로킹 호출(동기 DB, Sleep, .Wait()) 금지. 소켓 I/O 와 같은 스레드풀을 쓴다.
/// </summary>
public abstract class Actor<TEvent>
{
    private const int MaxEventsPerRun = 64;

    /// <summary>
    /// 스레드풀에 넘길 작업 항목. IThreadPoolWorkItem 을 Actor 가 직접 구현하면
    /// 외부에서 캐스팅해 Execute 를 직접 호출할 수 있어(_scheduled 우회 → 동시 실행) 안쪽에 숨긴다.
    /// 액터당 1회 할당이며, 예약마다 델리게이트를 할당하지 않는다.
    /// </summary>
    private sealed class Runner(Actor<TEvent> owner) : IThreadPoolWorkItem
    {
        public void Execute() => owner.Run();
    }

    private readonly ConcurrentQueue<TEvent> _mailbox = new();
    private readonly Runner _runner;
    private int _scheduled;

    protected Actor() => _runner = new Runner(this);

    /// <summary>어느 스레드에서 호출해도 된다.</summary>
    public void Post(TEvent ev)
    {
        _mailbox.Enqueue(ev);
        TrySchedule();
    }

    private void TrySchedule()
    {
        if (Interlocked.CompareExchange(ref _scheduled, 1, 0) == 0)
            ThreadPool.UnsafeQueueUserWorkItem(_runner, preferLocal: false);
    }

    private void Run()
    {
        for (int i = 0; i < MaxEventsPerRun && _mailbox.TryDequeue(out var ev); i++)
        {
            try
            {
                OnEvent(ev);
            }
            catch (Exception ex)
            {
                // 이벤트 하나의 실패가 액터를 멈추지 않도록 한다.
                OnError(ev, ex);
            }
        }

        // Exchange 는 full fence 라 아래 IsEmpty 확인이 앞으로 당겨지지 않는다.
        // Post 쪽이 _scheduled == 1 을 보고 예약을 건너뛴 경우에도, 여기서 남은 항목을 보고 다시 예약한다.
        Interlocked.Exchange(ref _scheduled, 0);
        if (!_mailbox.IsEmpty)
            TrySchedule();
    }

    protected abstract void OnEvent(TEvent ev);

    protected virtual void OnError(TEvent ev, Exception ex) =>
        Console.WriteLine($"[{GetType().Name}] event {ev?.GetType().Name} failed: {ex}");
}
