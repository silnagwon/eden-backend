using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Core.Dto.Response;
using EdenBackend.Core.Sockets;
using EdenBackend.InGame;
using EdenBackend.Players;

namespace EdenBackend.OutGame;

/// <summary>
/// OutGame 패킷 처리. 모두 OutGame 스레드에서 실행된다.
///
/// 검증은 두 단계로 나뉜다.
///   형식 검증 (빈 문자열, null, 범위 등) : 각 Request 의 [MemoryPackOnDeserialized] Validate.
///                                          실패하면 InvalidDataException → 연결 종료. 여기까지 오지 않는다.
///   규칙 검증 (상태, 권한, 길이 제한 등)  : 이 파일. 실패하면 Result 로 응답한다.
/// </summary>
public sealed partial class OutGameWorld
{
    private const int NicknameMaxLength = 16;

    private void HandlePacket(Player player, IPacket packet)
    {
        switch (packet)
        {
            case SetNicknameRequest req: OnSetNickname(player, req); break;
            case CustomizeCharacterRoomRequest req: OnCustomizeCharacter(player, req); break;
            case GetAllRoomRequest: OnGetAllRoom(player); break;
            case CreateRoomRequest req: OnCreateRoom(player, req); break;
            case JoinRoomRequest req: OnJoinRoom(player, req); break;
            case ExitRoomRequest req: OnExitRoom(player, req); break;
            case RemoveRoomRequest req: OnRemoveRoom(player, req); break;
            case ReadyRequest req: OnReady(player, req); break;
            case StartGameRequest req: OnStartGame(player, req); break;
            case KickRequest req: OnKick(player, req); break;
            default:
                // 서버 → 클라 전용 패킷을 클라가 보낸 경우 등
                Console.WriteLine($"[OutGame] ignored {packet.GetType().Name} from {player}");
                break;
        }
    }

    // ------------------------------------------------------------------
    // 접속 / 플레이어
    // ------------------------------------------------------------------

    private void OnPlayerDisconnected(Player player)
    {
        if (player.Room != null)
            LeaveRoom(player, EliminateReason.Disconnected);

        _players.Remove(player.Id);
    }

    private void OnSetNickname(Player player, SetNicknameRequest req)
    {
        string nickname = req.nickname.Trim(); // 공백만 있는 경우는 Validate 에서 걸러짐
        if (nickname.Length > NicknameMaxLength)
        {
            player.Send(new SetNicknameResponse { result = Result.InvalidNickname, playerId = player.Id });
            return;
        }

        player.Nickname = nickname;
        player.Send(new SetNicknameResponse { result = Result.Ok, playerId = player.Id });
        player.Room?.BroadcastState();
    }

    private void OnCustomizeCharacter(Player player, CustomizeCharacterRoomRequest req)
    {
        // colorId / faceId 범위(1~12)는 Validate 에서 걸러짐
        if (player.Room is { IsPlaying: true })
        {
            player.Send(new CustomizeCharacterResponse { result = Result.GameInProgress });
            return;
        }

        player.ColorId = req.colorId;
        player.FaceId = req.faceId;
        player.Send(new CustomizeCharacterResponse { result = Result.Ok });
        player.Room?.BroadcastState();
    }

    // ------------------------------------------------------------------
    // 방 조회 / 생성 / 참가 / 나가기 / 제거
    // ------------------------------------------------------------------

    /// <summary>전체 목록을 40개씩 나눠 보낸다. 마지막 조각에 isLast = true.</summary>
    private void OnGetAllRoom(Player player)
    {
        const int chunkSize = 40; // 패킷 하나의 크기 제한(MaxPacketSize) 안에 들어가도록

        RoomSummary[] all = _rooms.Values.Select(r => r.ToSummary()).ToArray();
        int offset = 0;
        do
        {
            int count = Math.Min(chunkSize, all.Length - offset);
            player.Send(new GetAllRoomResponse
            {
                rooms = all.AsSpan(offset, count).ToArray(),
                isLast = offset + count >= all.Length,
            });
            offset += count;
        } while (offset < all.Length);
    }

    private void OnCreateRoom(Player player, CreateRoomRequest req)
    {
        Result result = ValidateCreateRoom(player, req, out string name, out string? password);
        if (result != Result.Ok)
        {
            player.Send(new CreateRoomResponse { result = result, roomId = 0 });
            return;
        }

        var room = new Room(++_nextRoomId, name, req.maxPlayers, req.specialRole, password, owner: player, this);
        _rooms.Add(room.Id, room);
        player.Room = room;

        player.Send(new CreateRoomResponse { result = Result.Ok, roomId = room.Id });
        room.BroadcastState();
    }

    private static Result ValidateCreateRoom(Player player, CreateRoomRequest req, out string name, out string? password)
    {
        // 빈 이름, specialRole null, maxPlayers > 12, 직업 합 > maxPlayers 는 Validate 에서 걸러짐
        name = req.roomName.Trim();
        password = Room.NormalizePassword(req.password);

        if (player.Nickname == null) return Result.NicknameRequired;
        if (player.Room != null) return Result.AlreadyInRoom;
        if (name.Length > Room.NameMaxLength) return Result.InvalidRoomName;
        if (!Room.ValidateSettings(req.maxPlayers, req.specialRole)) return Result.InvalidRoomSettings;
        if (password is { Length: > Room.PasswordMaxLength }) return Result.InvalidPassword;
        return Result.Ok;
    }

    private void OnJoinRoom(Player player, JoinRoomRequest req)
    {
        Result result;
        if (player.Nickname == null) result = Result.NicknameRequired;
        else if (player.Room != null) result = Result.AlreadyInRoom;
        else if (!_rooms.TryGetValue(req.roomId, out var room)) result = Result.RoomNotFound;
        else if (room.IsPlaying) result = Result.GameInProgress;
        else if (!room.CheckPassword(req.password)) result = Result.WrongPassword;
        else if (room.IsFull) result = Result.RoomFull;
        else
        {
            room.AddMember(player);
            player.Room = room;
            player.Send(new JoinRoomResponse { result = Result.Ok, roomId = room.Id });
            room.BroadcastState();
            return;
        }

        player.Send(new JoinRoomResponse { result = result, roomId = req.roomId });
    }

    private void OnExitRoom(Player player, ExitRoomRequest req)
    {
        if (player.Room is not { } room || room.Id != req.roomId)
        {
            player.Send(new ExitRoomResponse { result = Result.NotInRoom });
            return;
        }

        LeaveRoom(player, EliminateReason.Left);
        player.Send(new ExitRoomResponse { result = Result.Ok });
    }

    /// <summary>
    /// 방에서 내보낸다. (자발적 퇴장, 접속 종료)
    /// 방장이면 가장 먼저 들어온 사람에게 위임하고, 아무도 없으면 방을 삭제한다.
    /// 게임 중이면 방 액터에 탈락을 알린다.
    /// </summary>
    private void LeaveRoom(Player player, EliminateReason reason)
    {
        var room = player.Room!;
        room.RemoveMember(player);
        player.Room = null;

        if (room.IsPlaying)
            room.Post(new RoomEvent.PlayerLeft(player, reason));

        if (room.MemberCount == 0)
            _rooms.Remove(room.Id);
        else
            room.BroadcastState();
    }

    private void OnRemoveRoom(Player player, RemoveRoomRequest req)
    {
        Result result;
        if (player.Room is not { } room || room.Id != req.roomId) result = Result.NotInRoom;
        else if (room.Owner != player) result = Result.NotOwner;
        else if (room.IsPlaying) result = Result.GameInProgress;
        else
        {
            var notify = new RoomRemovedNotification { roomId = room.Id };
            foreach (var member in room.RemoveAllMembers())
            {
                member.Room = null;
                if (member != player)
                    member.Send(notify);
            }

            _rooms.Remove(room.Id);
            result = Result.Ok;
        }

        player.Send(new RemoveRoomResponse { result = result });
    }

    // ------------------------------------------------------------------
    // 대기실: 준비 / 시작 / 강퇴
    // ------------------------------------------------------------------

    private void OnReady(Player player, ReadyRequest req)
    {
        Result result;
        if (player.Room is not { } room) result = Result.NotInRoom;
        else if (room.IsPlaying) result = Result.GameInProgress;
        else if (room.Owner == player) result = Result.InvalidState; // 방장은 준비 대상이 아님
        else
        {
            room.SetReady(player, req.isReady);
            player.Send(new ReadyResponse { result = Result.Ok });
            room.BroadcastState();
            return;
        }

        player.Send(new ReadyResponse { result = result });
    }

    private void OnStartGame(Player player, StartGameRequest req)
    {
        Result result;
        if (player.Room is not { } room || room.Id != req.roomId) result = Result.NotInRoom;
        else if (room.Owner != player) result = Result.NotOwner;
        else if (room.IsPlaying) result = Result.GameInProgress;
        else if ((result = room.CanStart()) == Result.Ok)
        {
            room.IsPlaying = true;
            room.Post(new RoomEvent.StartGame(room.SnapshotPlayers()));
            player.Send(new StartGameResponse { result = Result.Ok });
            room.BroadcastState();
            return;
        }

        player.Send(new StartGameResponse { result = result });
    }

    private void OnKick(Player player, KickRequest req)
    {
        Result result;
        if (player.Room is not { } room) result = Result.NotInRoom;
        else if (room.Owner != player) result = Result.NotOwner;
        else if (room.IsPlaying) result = Result.GameInProgress;
        else if (req.targetPlayerId == player.Id) result = Result.CannotKickSelf;
        else if (room.FindMember(req.targetPlayerId) is not { } target) result = Result.TargetNotFound;
        else
        {
            room.RemoveMember(target);
            target.Room = null;
            target.Send(new KickedNotification { roomId = room.Id });
            player.Send(new KickResponse { result = Result.Ok });
            room.BroadcastState();
            return;
        }

        player.Send(new KickResponse { result = result });
    }

    // ------------------------------------------------------------------
    // 방 액터 → OutGame
    // ------------------------------------------------------------------

    private void OnGameEnded(Room room)
    {
        // 게임 도중 전원이 나가 이미 삭제된 방이면 무시
        if (!_rooms.TryGetValue(room.Id, out var current) || current != room)
            return;

        room.IsPlaying = false;
        room.ResetReady();
        room.BroadcastState();
    }
}
