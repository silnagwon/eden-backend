
namespace EdenBackend.Core.Sockets;

public enum NetEventType : byte
{
    Connected,
    Received,
    Disconnected,
}

/// <summary>
/// 패킷 처리 큐에 들어가는 항목.
/// 한 세션 기준으로 항상 Connected → Received* → Disconnected 순서가 보장된다.
/// </summary>
public readonly record struct NetEvent(NetEventType Type, Session Session, IPacket? Packet)
{
    public static NetEvent Connected(Session session) => new(NetEventType.Connected, session, null);
    public static NetEvent Received(Session session, IPacket packet) => new(NetEventType.Received, session, packet);
    public static NetEvent Disconnected(Session session) => new(NetEventType.Disconnected, session, null);
}
