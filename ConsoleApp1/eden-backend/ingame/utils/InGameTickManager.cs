namespace EdenBackend.InGame.Utils;

/// <summary>
/// 방 하나의 지연 실행 관리. <c>Invoke(20, callback)</c> 이면 20틱(초) 뒤에 callback 을 실행한다.
///
///   방 액터 전용 (lock 없음). 방이 RoomEvent.Tick 을 받을 때마다 <see cref="Tick" /> 을 호출한다.
///   틱은 RoomTimer 가 1초마다 보내므로, 요청 시점에 따라 실제로는 (n-1, n] 초 뒤에 실행된다.
///
/// 구조
///   우선순위 큐에 "실행할 틱 번호(현재 틱 + n)" 를 넣는다. 틱마다 맨 위만 보고 때가 된 것만 꺼낸다.
///   (남은 시간을 매번 줄이지 않아도 되고, 넣기/꺼내기 모두 O(log n))
///   실행 틱이 같으면 넣은 순서대로 실행한다.
///
/// 취소
///   Invoke 가 돌려준 <see cref="Handle" /> 의 Cancel(). 큐에서 바로 빼지 않고 표시만 해 두었다가
///   꺼낼 때 건너뛴다. (O(1), 콜백 참조는 즉시 놓는다)
/// </summary>
public sealed class InGameTickManager
{
    /// <summary>예약 하나. Cancel 로 취소한다.</summary>
    public sealed class Handle
    {
        private Action? _callback;

        internal Handle(Action callback, long dueTick)
        {
            _callback = callback;
            DueTick = dueTick;
        }

        /// <summary>실행될 틱 번호.</summary>
        public long DueTick { get; }

        /// <summary>아직 실행도 취소도 되지 않았는지.</summary>
        public bool IsPending => _callback != null;

        /// <summary>취소한다. 이미 실행됐거나 취소됐으면 아무 일도 없다.</summary>
        public void Cancel() => _callback = null;

        internal Action? Take()
        {
            var callback = _callback;
            _callback = null;
            return callback;
        }
    }

    private readonly PriorityQueue<Handle, (long DueTick, long Seq)> _queue = new();
    private long _seq; // 같은 틱 안에서 넣은 순서 유지용

    /// <summary>지금까지 지난 틱 수.</summary>
    public long CurrentTick { get; private set; }

    /// <summary>큐에 남은 예약 수. (취소됐지만 아직 꺼내지 않은 것 포함)</summary>
    public int Count => _queue.Count;

    /// <summary>
    /// seconds 틱 뒤에 callback 을 실행한다. 0 이하는 다음 틱에 실행한다.
    /// 콜백 안에서 Invoke 해도 된다. (가장 빨라야 다음 틱)
    /// </summary>
    public Handle Invoke(int seconds, Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);

        long due = CurrentTick + Math.Max(seconds, 1);
        var handle = new Handle(callback, due);
        _queue.Enqueue(handle, (due, _seq++));
        return handle;
    }

    /// <summary>
    /// 1틱 진행하고, 때가 된 콜백을 실행한다. 방 액터에서 RoomEvent.Tick 마다 호출한다.
    /// 콜백 하나가 예외를 던져도 나머지는 실행한다.
    /// </summary>
    public void Tick()
    {
        CurrentTick++;

        while (_queue.TryPeek(out var handle, out var priority) && priority.DueTick <= CurrentTick)
        {
            _queue.Dequeue();

            if (handle.Take() is not { } callback)
                continue; // 취소됨

            try
            {
                callback();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[InGameTickManager] callback failed at tick {CurrentTick}: {ex}");
            }
        }
    }

    /// <summary>예약을 모두 취소한다. 게임 종료 / 방 닫힘 시 호출한다. 틱 번호는 유지된다.</summary>
    public void Clear()
    {
        while (_queue.TryDequeue(out var handle, out _))
            handle.Cancel();
    }
}
