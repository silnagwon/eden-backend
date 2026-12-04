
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
/// Target / Packet 은 Received 일 때만 의미가 있다.
/// </summary>
public readonly record struct NetEvent(NetEventType Type, Session Session, PacketTarget Target, IPacket? Packet)
{
    public static NetEvent Connected(Session session) => new(NetEventType.Connected, session, default, null);
    public static NetEvent Received(Session session, PacketTarget target, IPacket packet) => new(NetEventType.Received, session, target, packet);
    public static NetEvent Disconnected(Session session) => new(NetEventType.Disconnected, session, default, null);
}
