using System.Buffers;
using System.Buffers.Binary;

namespace EdenBackend.Core.Sockets;

/// <summary>
/// 패킷 프레이밍 규격. TCP 는 스트림이므로 패킷 경계를 헤더로 만든다.
///
///   | size (ushort, LE) | id (ushort, LE) | body (MemoryPack, size - 4 bytes) |
///
/// size 는 헤더를 포함한 전체 길이.
/// </summary>
public static class PacketHeader
{
    public const int Size = 4;

    public static void Write(Span<byte> destination, ushort totalSize, ushort id)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(destination, totalSize);
        BinaryPrimitives.WriteUInt16LittleEndian(destination.Slice(2), id);
    }

    /// <summary>
    /// buffer 앞부분에서 완성된 패킷 하나를 잘라낸다. 데이터가 모자라면 false.
    /// 성공 시 buffer 는 잘라낸 패킷 뒤로 전진한다.
    /// </summary>
    /// <exception cref="InvalidDataException">size 필드가 비정상일 때 (프로토콜 위반)</exception>
    public static bool TryReadFrame(ref ReadOnlySequence<byte> buffer, int maxPacketSize,
        out ushort id, out ReadOnlySequence<byte> body)
    {
        id = 0;
        body = default;

        if (buffer.Length < Size)
            return false;

        Span<byte> header = stackalloc byte[Size];
        buffer.Slice(0, Size).CopyTo(header);

        ushort totalSize = BinaryPrimitives.ReadUInt16LittleEndian(header);
        if (totalSize < Size || totalSize > maxPacketSize)
            throw new InvalidDataException($"invalid packet size: {totalSize}");

        if (buffer.Length < totalSize)
            return false;

        id = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(2));
        body = buffer.Slice(Size, totalSize - Size);
        buffer = buffer.Slice(totalSize);
        return true;
    }
}
