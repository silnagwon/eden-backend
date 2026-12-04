namespace EdenBackend.Core.Sockets;

/// <summary>
/// 패킷 헤더의 구분 바이트. 수신 패킷을 어느 이벤트 큐로 보낼지 결정한다.
/// 0 은 비워 둔다. (0 으로 채워진 쓰레기 데이터를 프로토콜 위반으로 걸러내기 위함)
/// </summary>
public enum PacketTarget : byte
{
    OutGame = 1,
    InGame = 2,
}
