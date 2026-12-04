using System.Buffers;
using EdenBackend.Core.Dto;
using MemoryPack;

namespace EdenBackend.Core.Sockets;

/// <summary>
/// 패킷 (target, id) ↔ 타입 매핑과 MemoryPack 직렬화/역직렬화.
/// 등록은 서버 시작 전에만 하고, 시작 후에는 읽기 전용으로 여러 I/O 스레드에서 동시에 사용한다.
/// </summary>
public sealed class PacketRegistry
{
    private delegate IPacket Deserializer(in ReadOnlySequence<byte> body);

    private readonly record struct Entry(PacketTarget Target, Type Type, Deserializer Deserialize);

    private readonly Dictionary<ushort, Entry> _byId = new();
    private readonly Dictionary<Type, (ushort Id, PacketTarget Target)> _byType = new();
    private bool _frozen;


    public void Init()
    {
        _byId.Clear();
        _byType.Clear();
        _frozen = false;
        //패킷 타입/ID 등록

        // OutGame
        this.Register<InitCompleteReq>(PacketTarget.OutGame, PacketId.InitCompleteReq)
            .Register<InitCompleteRes>(PacketTarget.OutGame, PacketId.InitCompleteRes)
            .Register<SetNicknameReq>(PacketTarget.OutGame, PacketId.SetNicknameReq)
            .Register<SetNicknameRes>(PacketTarget.OutGame, PacketId.SetNicknameRes)
            .Register<RoomListReq>(PacketTarget.OutGame, PacketId.RoomListReq)
            .Register<RoomListRes>(PacketTarget.OutGame, PacketId.RoomListRes)
            .Register<CreateRoomReq>(PacketTarget.OutGame, PacketId.CreateRoomReq)
            .Register<CreateRoomRes>(PacketTarget.OutGame, PacketId.CreateRoomRes)
            .Register<JoinRoomReq>(PacketTarget.OutGame, PacketId.JoinRoomReq)
            .Register<JoinRoomRes>(PacketTarget.OutGame, PacketId.JoinRoomRes)
            .Register<LeaveRoomReq>(PacketTarget.OutGame, PacketId.LeaveRoomReq)
            .Register<LeaveRoomRes>(PacketTarget.OutGame, PacketId.LeaveRoomRes)
            .Register<DeleteRoomReq>(PacketTarget.OutGame, PacketId.DeleteRoomReq)
            .Register<DeleteRoomRes>(PacketTarget.OutGame, PacketId.DeleteRoomRes)
            .Register<ReadyReq>(PacketTarget.OutGame, PacketId.ReadyReq)
            .Register<ReadyRes>(PacketTarget.OutGame, PacketId.ReadyRes)
            .Register<StartGameReq>(PacketTarget.OutGame, PacketId.StartGameReq)
            .Register<StartGameRes>(PacketTarget.OutGame, PacketId.StartGameRes)
            .Register<KickReq>(PacketTarget.OutGame, PacketId.KickReq)
            .Register<KickRes>(PacketTarget.OutGame, PacketId.KickRes)
            .Register<ChatReq>(PacketTarget.OutGame, PacketId.ChatReq)
            .Register<RoomStateNotify>(PacketTarget.OutGame, PacketId.RoomStateNotify)
            .Register<KickedNotify>(PacketTarget.OutGame, PacketId.KickedNotify)
            .Register<RoomDeletedNotify>(PacketTarget.OutGame, PacketId.RoomDeletedNotify)
            .Register<ChatNotify>(PacketTarget.OutGame, PacketId.ChatNotify);

        // InGame
        this.Register<MorningCardUseReq>(PacketTarget.InGame, PacketId.MorningCardUseReq)
            .Register<MorningDefenseReactReq>(PacketTarget.InGame, PacketId.MorningDefenseReactReq)
            .Register<EndTurnReq>(PacketTarget.InGame, PacketId.EndTurnReq)
            .Register<NightCardSubmitReq>(PacketTarget.InGame, PacketId.NightCardSubmitReq)
            .Register<NightCardSkipReq>(PacketTarget.InGame, PacketId.NightCardSkipReq)
            .Register<DiscardExcessReq>(PacketTarget.InGame, PacketId.DiscardExcessReq)
            .Register<PoliceAbilityReq>(PacketTarget.InGame, PacketId.PoliceAbilityReq)
            .Register<ResyncReq>(PacketTarget.InGame, PacketId.ResyncReq)
            .Register<GameStartedNotify>(PacketTarget.InGame, PacketId.GameStartedNotify)
            .Register<PlayerEliminatedNotify>(PacketTarget.InGame, PacketId.PlayerEliminatedNotify)
            .Register<GameEndedNotify>(PacketTarget.InGame, PacketId.GameEndedNotify);
    }

    private PacketRegistry Register<T>(PacketTarget target, PacketId packetId) where T : class, IPacket
    {
        ushort id = (ushort)packetId;

        if (_frozen)
            throw new InvalidOperationException("PacketRegistry is frozen after server start.");
        if (!Enum.IsDefined(target))
            throw new ArgumentOutOfRangeException(nameof(target));
        if (_byId.ContainsKey(id))
            throw new ArgumentException($"packet id {id} is already registered.", nameof(packetId));
        if (_byType.ContainsKey(typeof(T)))
            throw new ArgumentException($"{typeof(T).Name} is already registered.");

        _byId[id] = new Entry(target, typeof(T), (in ReadOnlySequence<byte> body) =>
            MemoryPackSerializer.Deserialize<T>(body)
            ?? throw new InvalidDataException($"packet {id} ({typeof(T).Name}) deserialized to null"));
        _byType[typeof(T)] = (id, target);
        return this;
    }

    internal void Freeze() => _frozen = true;

    /// <summary>
    /// 수신 body 를 등록된 타입으로 역직렬화한다.
    /// 미등록 id, 등록된 target 과 다른 target 은 InvalidDataException (프로토콜 위반).
    /// body 가 깨져 있으면 MemoryPackSerializationException.
    /// </summary>
    internal IPacket Deserialize(ushort id, PacketTarget target, in ReadOnlySequence<byte> body)
    {
        if (!_byId.TryGetValue(id, out var entry))
            throw new InvalidDataException($"unknown packet id: {id}");
        if (entry.Target != target)
            throw new InvalidDataException(
                $"target mismatch for {entry.Type.Name}: expected {entry.Target}, got {(byte)target}");

        return entry.Deserialize(body);
    }

    /// <summary>
    /// 패킷을 헤더 포함 전송용 프레임으로 만든다.
    /// 브로드캐스트 시에는 한 번만 만들어 여러 세션에 Session.SendFrame 으로 보내면 된다.
    /// </summary>
    public byte[] Serialize(IPacket packet)
    {
        var type = packet.GetType();
        if (!_byType.TryGetValue(type, out var key))
            throw new ArgumentException($"{type.Name} is not registered.", nameof(packet));

        var writer = new ArrayBufferWriter<byte>(256);
        writer.GetSpan(PacketHeader.Size);
        writer.Advance(PacketHeader.Size);
        MemoryPackSerializer.Serialize(type, writer, packet);

        int total = writer.WrittenCount;
        if (total > ushort.MaxValue)
            throw new InvalidOperationException($"{type.Name} is too large: {total} bytes");

        byte[] frame = writer.WrittenSpan.ToArray();
        PacketHeader.Write(frame, (ushort)total, key.Id, key.Target);
        return frame;
    }
}
