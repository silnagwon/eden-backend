namespace EdenBackend.Core.Sockets;

/// <summary>
/// 소켓 서버 동작 파라미터.
/// </summary>
public sealed class ServerOptions
{
    /// <summary>서버를 끌 때 각 스레드 / 작업이 끝나기를 기다리는 최대 시간.</summary>
    public static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(5);

    public int Port { get; init; } = 7777;

    /// <summary>
    /// 리눅스에서 리스너에 SO_REUSEPORT 를 건다. 무중단 배포 때 새 버전이 옛 버전과 같은 포트를 함께 열기 위해서다.
    /// 두 프로세스 모두 이 옵션을 켜고 같은 사용자로 실행되어야 한다. (deploy/README.md 참고)
    /// </summary>
    public bool ReusePort { get; init; } = true;

    /// <summary>
    /// 정리 모드(SIGTERM)에서 진행 중인 게임이 끝나기를 기다리는 최대 시간. 지나면 남은 게임이 있어도 종료한다.
    /// deploy/eden@.service 의 TimeoutStopSec 은 이보다 길어야 한다.
    /// </summary>
    public TimeSpan DrainTimeout { get; init; } = TimeSpan.FromHours(1);

    /// <summary>listen backlog (accept 대기열 길이). 접속 폭주 시 SYN 드랍을 줄인다.</summary>
    public int Backlog { get; init; } = 1024;

    /// <summary>동시 접속 상한. 초과 접속은 accept 직후 바로 끊는다.</summary>
    public int MaxSessions { get; init; } = 30_000;

    /// <summary>패킷 1개 최대 크기(헤더 포함). 헤더 size 필드가 ushort 이므로 65535 이하.</summary>
    public int MaxPacketSize { get; init; } = 8 * 1024;

    /// <summary>
    /// 세션당 송신 대기 바이트 상한. 초과하면 느린/죽은 클라이언트로 보고 연결을 끊는다.
    /// 30,000 세션 × 256KB = 최악의 경우 약 7.5GB 이므로, 실측 후 조정할 것.
    /// </summary>
    public long MaxPendingSendBytes { get; init; } = 256 * 1024;

    /// <summary>
    /// Session.CloseAfterSend 가 남은 패킷이 전송되기를 기다리는 최대 시간.
    /// 상대가 데이터를 읽지 않으면 전송이 끝나지 않으므로, 지나면 남은 패킷을 버리고 끊는다.
    /// </summary>
    public TimeSpan CloseFlushTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Nagle 비활성화 여부.</summary>
    public bool NoDelay { get; init; } = true;

    /// <summary>
    /// 이 시간 동안 아무 데이터도 오지 않으면 끊긴 것으로 보고 연결을 닫는다. (클라의 전송 간격은 5초)
    /// HeartbeatRequest 를 한 번이라도 보낸 세션에만 적용한다. 하트비트를 보내지 않는 클라까지 적용하면
    /// 대기실에서 가만히 있는 정상 유저가 끊기기 때문이다. 그런 세션은 아래 TCP keep-alive 로만 감지한다.
    /// 게임 중에 끊기면 탈락이므로, 짧은 네트워크 끊김은 넘길 수 있게 여유를 둔다.
    /// </summary>
    public TimeSpan HeartbeatTimeout { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>
    /// TCP keep-alive. 유휴 상태가 KeepAliveTime 초 이어지면 OS 가 KeepAliveInterval 초 간격으로 확인하고,
    /// KeepAliveRetryCount 번 응답이 없으면 연결을 끊는다. 클라 코드와 무관하게 동작하지만,
    /// 상대 OS 만 살아 있으면 응답하므로 멈춘 클라이언트는 감지하지 못한다.
    /// </summary>
    public int KeepAliveTime { get; init; } = 10;
    public int KeepAliveInterval { get; init; } = 5;
    public int KeepAliveRetryCount { get; init; } = 3;

    /// <summary>세션당 요청 빈도 제한. 초당 이만큼은 계속 보내도 된다. (동작은 RequestLimiter 참고)</summary>
    public int MaxRequestsPerSecond { get; init; } = 20;

    /// <summary>한꺼번에 몰려도 처리해 주는 요청 수. 넘는 패킷은 응답 없이 버린다.</summary>
    public int RequestBurst { get; init; } = 40;

    /// <summary>처리 속도보다 이만큼 앞서 보내면 폭주로 보고 연결을 끊는다.</summary>
    public int RequestFloodLimit { get; init; } = 200;
}
