namespace EdenBackend.Core.Sockets;

/// <summary>
/// 모든 패킷 DTO 가 구현하는 마커 인터페이스.
/// 구현 타입은 [MemoryPackable] partial class 여야 하며, PacketRegistry 에 id 와 함께 등록해야 한다.
/// </summary>
public interface IPacket
{
}
