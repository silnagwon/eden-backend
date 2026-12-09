using EdenBackend.Core.Utils;

namespace EdenBackend.Core.Sockets;

/// <summary>
/// 패킷 처리 큐. 생산자는 여러 I/O 스레드, 소비자는 SocketManager 스레드 하나.
/// </summary>
public sealed class PacketQueue : BlockingEventQueue<NetEvent>
{
}
