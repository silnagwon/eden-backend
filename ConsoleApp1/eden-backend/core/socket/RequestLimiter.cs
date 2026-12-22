namespace EdenBackend.Core.Sockets;

internal enum RequestLimitResult : byte
{
    Allow,

    /// <summary>한도 초과. 이 패킷만 버린다.</summary>
    Drop,

    /// <summary>초과가 계속 쌓임. 연결을 끊는다.</summary>
    Disconnect,
}

/// <summary>
/// 세션 하나의 요청 빈도 제한 (leaky bucket). 수신 루프에서만 쓰므로 lock 이 없다.
///
/// 패킷마다 수위가 1 오르고, 초당 MaxRequestsPerSecond 만큼 내려간다.
///   수위 ≤ RequestBurst      : 통과. 화면 전환처럼 잠깐 몰리는 요청은 허용된다.
///   수위 ≤ RequestFloodLimit : 버림. 버린 패킷도 수위를 올리므로, 멈추지 않고 계속 보내면 결국 끊긴다.
///   그 이상                  : 연결 종료
/// </summary>
internal sealed class RequestLimiter(ServerOptions options, long now)
{
    private double _level;
    private long _updatedAt = now;

    /// <param name="now">Environment.TickCount64 (ms)</param>
    public RequestLimitResult Check(long now)
    {
        double drained = (now - _updatedAt) * options.MaxRequestsPerSecond / 1000.0;
        _level = Math.Max(0, _level - drained) + 1;
        _updatedAt = now;

        if (_level <= options.RequestBurst) return RequestLimitResult.Allow;
        if (_level <= options.RequestFloodLimit) return RequestLimitResult.Drop;
        return RequestLimitResult.Disconnect;
    }
}
