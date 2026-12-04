namespace EdenBackend.Core.Sockets;

/// <summary>
/// 패킷 처리 큐에서 꺼낸 이벤트를 받는 쪽. 모두 SocketManager 스레드에서 호출된다.
/// 여기서 오래 걸리는 작업을 하면 전체 수신 처리가 밀리므로, 각 로직 큐로 넘기기만 해야 한다.
/// </summary>
public interface INetEventHandler
{
    void OnConnected(Session session);
    void OnReceived(Session session, PacketTarget target, IPacket packet);
    void OnDisconnected(Session session);
}
