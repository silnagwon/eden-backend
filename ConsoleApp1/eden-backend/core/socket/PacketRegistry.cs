using System.Buffers;
using MemoryPack;

namespace EdenBackend.Core.Sockets;

/// <summary>
/// 패킷 id ↔ 타입 매핑과 MemoryPack 직렬화/역직렬화.
/// 등록은 서버 시작 전에만 하고, 시작 후에는 읽기 전용으로 여러 I/O 스레드에서 동시에 사용한다.
/// </summary>
public sealed class PacketRegistry
{
    private delegate IPacket Deserializer(in ReadOnlySequence<byte> body);

    private readonly Dictionary<ushort, Deserializer> _deserializers = new();
    private readonly Dictionary<Type, ushort> _ids = new();
    private bool _frozen;


    public void Init()
    {
        _deserializers.Clear();
        _ids.Clear();
        _frozen = false;
        //패킷 타입/ID 등록
        //this.Register<APacket>().Register<BPacket>()
    }
    private PacketRegistry Register<T>(ushort id) where T : class, IPacket
    {
        if (_frozen)
            throw new InvalidOperationException("PacketRegistry is frozen after server start.");
        if (_deserializers.ContainsKey(id))
            throw new ArgumentException($"packet id {id} is already registered.", nameof(id));
        if (_ids.ContainsKey(typeof(T)))
            throw new ArgumentException($"{typeof(T).Name} is already registered.");

        _deserializers[id] = (in ReadOnlySequence<byte> body) =>
            MemoryPackSerializer.Deserialize<T>(body)
            ?? throw new InvalidDataException($"packet {id} ({typeof(T).Name}) deserialized to null");
        _ids[typeof(T)] = id;
        return this;
    }

    internal void Freeze() => _frozen = true;

    /// <summary>
    /// 수신 body 를 등록된 타입으로 역직렬화한다.
    /// 미등록 id 는 false, body 가 깨져 있으면 예외(MemoryPackSerializationException 등).
    /// </summary>
    internal bool TryDeserialize(ushort id, in ReadOnlySequence<byte> body, out IPacket? packet)
    {
        if (!_deserializers.TryGetValue(id, out var deserializer))
        {
            packet = null;
            return false;
        }

        packet = deserializer(body);
        return true;
    }

    /// <summary>
    /// 패킷을 헤더 포함 전송용 프레임으로 만든다.
    /// 브로드캐스트 시에는 한 번만 만들어 여러 세션에 Session.SendFrame 으로 보내면 된다.
    /// </summary>
    public byte[] Serialize(IPacket packet)
    {
        var type = packet.GetType();
        if (!_ids.TryGetValue(type, out ushort id))
            throw new ArgumentException($"{type.Name} is not registered.", nameof(packet));

        var writer = new ArrayBufferWriter<byte>(256);
        writer.GetSpan(PacketHeader.Size);
        writer.Advance(PacketHeader.Size);
        MemoryPackSerializer.Serialize(type, writer, packet);

        int total = writer.WrittenCount;
        if (total > ushort.MaxValue)
            throw new InvalidOperationException($"{type.Name} is too large: {total} bytes");

        byte[] frame = writer.WrittenSpan.ToArray();
        PacketHeader.Write(frame, (ushort)total, id);
        return frame;
    }
}
