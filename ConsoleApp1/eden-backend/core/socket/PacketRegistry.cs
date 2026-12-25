using System.Buffers;
using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Core.Dto.Response;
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

        const PacketTarget Out = PacketTarget.OutGame;
        const PacketTarget In = PacketTarget.InGame;

        // ---- Request (클라 → 서버)
        this.Register<GetAllRoomRequest>(Out, (ushort)RequestIds.GetAllRoom)
            .Register<CreateRoomRequest>(Out, (ushort)RequestIds.CreateRoom)
            .Register<JoinRoomRequest>(Out, (ushort)RequestIds.JoinRoom)
            .Register<ExitRoomRequest>(Out, (ushort)RequestIds.ExitRoom)
            .Register<RemoveRoomRequest>(Out, (ushort)RequestIds.RemoveRoom)
            .Register<CustomizeCharacterRoomRequest>(Out, (ushort)RequestIds.CustomizeCharacter)
            .Register<StartGameRequest>(Out, (ushort)RequestIds.StartGame)
            .Register<SetNicknameRequest>(Out, (ushort)RequestIds.SetNickname)
            .Register<ReadyRequest>(Out, (ushort)RequestIds.Ready)
            .Register<KickRequest>(Out, (ushort)RequestIds.Kick)
            .Register<HeartbeatRequest>(Out, (ushort)RequestIds.Heartbeat)
            .Register<ResumeSessionRequest>(Out, (ushort)RequestIds.ResumeSession)

            .Register<UseCardMorningRequest>(In, (ushort)RequestIds.UseCardMorning)
            .Register<GuardAttackMorningRequest>(In, (ushort)RequestIds.GuardAttackMorning)
            .Register<EndTurnRequest>(In, (ushort)RequestIds.EndTurn)
            .Register<UseCardNightRequest>(In, (ushort)RequestIds.UseCardNight)
            .Register<UseNoCardNightRequest>(In, (ushort)RequestIds.UseNoCardNight)
            .Register<DiscardCardRequest>(In, (ushort)RequestIds.DiscardCard)
            .Register<UsePoliceActiveRequest>(In, (ushort)RequestIds.UsePoliceActive)
            .Register<ChatRequest>(In, (ushort)RequestIds.Chat)
            .Register<SynchronizeStateRequest>(In, (ushort)RequestIds.SynchronizeState);

        // ---- Response (서버 → 클라)
        this.Register<GetAllRoomResponse>(Out, (ushort)ResponseIds.GetAllRoom)
            .Register<CreateRoomResponse>(Out, (ushort)ResponseIds.CreateRoom)
            .Register<JoinRoomResponse>(Out, (ushort)ResponseIds.JoinRoom)
            .Register<ExitRoomResponse>(Out, (ushort)ResponseIds.ExitRoom)
            .Register<RemoveRoomResponse>(Out, (ushort)ResponseIds.RemoveRoom)
            .Register<CustomizeCharacterResponse>(Out, (ushort)ResponseIds.CustomizeCharacter)
            .Register<StartGameResponse>(Out, (ushort)ResponseIds.StartGame)
            .Register<SetNicknameResponse>(Out, (ushort)ResponseIds.SetNickname)
            .Register<ReadyResponse>(Out, (ushort)ResponseIds.Ready)
            .Register<KickResponse>(Out, (ushort)ResponseIds.Kick)
            .Register<HeartbeatResponse>(Out, (ushort)ResponseIds.Heartbeat)
            .Register<ResumeSessionResponse>(Out, (ushort)ResponseIds.ResumeSession)

            .Register<SynchronizeStateResponse>(In, (ushort)ResponseIds.SynchronizeState)

            .Register<RoomStateNotification>(Out, (ushort)ResponseIds.RoomState)
            .Register<KickedNotification>(Out, (ushort)ResponseIds.Kicked)
            .Register<RoomRemovedNotification>(Out, (ushort)ResponseIds.RoomRemoved)

            .Register<HandUpdatedNotification>(In, (ushort)ResponseIds.HandUpdated)
            .Register<DiscardRequiredNotification>(In, (ushort)ResponseIds.DiscardRequired)

            .Register<RoundStartedNotification>(In, (ushort)ResponseIds.RoundStarted)
            .Register<NightStartedNotification>(In, (ushort)ResponseIds.NightStarted)
            .Register<NightResultNotification>(In, (ushort)ResponseIds.NightResult)
            .Register<PoliceResultNotification>(In, (ushort)ResponseIds.PoliceResult)
            .Register<MorningStartedNotification>(In, (ushort)ResponseIds.MorningStarted)
            .Register<TurnStartedNotification>(In, (ushort)ResponseIds.TurnStarted)

            .Register<GameStartedNotification>(In, (ushort)ResponseIds.GameStarted)
            .Register<PlayerEliminatedNotification>(In, (ushort)ResponseIds.PlayerEliminated)
            .Register<GameEndedNotification>(In, (ushort)ResponseIds.GameEnded)
            .Register<ChatNotification>(In, (ushort)ResponseIds.Chat)
            .Register<QuestAssignedNotification>(In, (ushort)ResponseIds.QuestAssigned)
            .Register<QuestCompletedNotification>(In, (ushort)ResponseIds.QuestCompleted)
            .Register<RoundResultNotification>(In, (ushort)ResponseIds.RoundResult)
            .Register<JobAssignedNotification>(In, (ushort)ResponseIds.JobAssigned)

            .Register<AttackGuardGuideNotification>(In, (ushort)ResponseIds.AttackGuardGuide)
            .Register<MorningCardUsedNotification>(In, (ushort)ResponseIds.MorningCardUsed)
            .Register<MorningAttackResultNotification>(In, (ushort)ResponseIds.MorningAttackResult);
    }

    private PacketRegistry Register<T>(PacketTarget target, ushort id) where T : class, IPacket
    {
        if (_frozen)
            throw new InvalidOperationException("PacketRegistry is frozen after server start.");
        if (!Enum.IsDefined(target))
            throw new ArgumentOutOfRangeException(nameof(target));
        if (_byId.ContainsKey(id))
            throw new ArgumentException($"packet id {id} is already registered.", nameof(id));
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
