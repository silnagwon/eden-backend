namespace EdenBackend.Core.Sockets;

/// <summary>
/// 소켓 서버 동작 파라미터.
/// </summary>
public sealed class ServerOptions
{
    public int Port { get; init; } = 7777;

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

    /// <summary>Nagle 비활성화 여부.</summary>
    public bool NoDelay { get; init; } = true;
}
