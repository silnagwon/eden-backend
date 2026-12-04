using EdenBackend.Core.Dto;
using EdenBackend.Core.Sockets;
using EdenBackend.InGame;
using EdenBackend.Players;

namespace EdenBackend.OutGame;

/// <summary>
/// OutGame 패킷 처리. 모두 OutGame 스레드에서 실행된다.
/// </summary>
public sealed partial class OutGameWorld
{
    private const int NicknameMaxLength = 16;
    private const int ChatMaxLength = 200;

    private void HandlePacket(Player player, IPacket packet)
    {
        if (packet is InitCompleteReq)
        {
            OnInitComplete(player);
            return;
        }

        if (!player.IsInitialized)
        {
            // 초기화 완료 전에는 다른 요청을 받지 않는다.
            if (MakeFailure(packet, Result.NotInitialized) is { } res)
                player.Send(res);
            return;
        }

        switch (packet)
        {
            case SetNicknameReq req: OnSetNickname(player, req); break;
            case RoomListReq req: OnRoomList(player, req); break;
            case CreateRoomReq req: OnCreateRoom(player, req); break;
            case JoinRoomReq req: OnJoinRoom(player, req); break;
            case LeaveRoomReq req: OnLeaveRoom(player, req); break;
            case DeleteRoomReq req: OnDeleteRoom(player, req); break;
            case ReadyReq req: OnReady(player, req); break;
            case StartGameReq req: OnStartGame(player, req); break;
            case KickReq req: OnKick(player, req); break;
            case ChatReq req: OnChat(player, req); break;
            default:
                // 서버 → 클라 전용 패킷을 클라가 보낸 경우 등
                Console.WriteLine($"[OutGame] ignored {packet.GetType().Name} from {player}");
                break;
        }
    }

    /// <summary>요청 패킷에 대응하는 실패 응답. 응답이 없는 요청이면 null.</summary>
    private static IPacket? MakeFailure(IPacket request, Result result) => request switch
    {
        SetNicknameReq => new SetNicknameRes { Result = result },
        RoomListReq => new RoomListRes { Result = result },
        CreateRoomReq => new CreateRoomRes { Result = result },
        JoinRoomReq r => new JoinRoomRes { Result = result, RoomId = r.RoomId },
        LeaveRoomReq => new LeaveRoomRes { Result = result },
        DeleteRoomReq => new DeleteRoomRes { Result = result },
        ReadyReq => new ReadyRes { Result = result },
        StartGameReq => new StartGameRes { Result = result },
        KickReq => new KickRes { Result = result },
        _ => null,
    };

    // ------------------------------------------------------------------
    // 접속 / 플레이어
    // ------------------------------------------------------------------

    private void OnInitComplete(Player player)
    {
        if (player.IsInitialized)
        {
            player.Send(new InitCompleteRes { Result = Result.AlreadyInitialized, PlayerId = player.Id });
            return;
        }

        player.IsInitialized = true;
        player.Send(new InitCompleteRes { Result = Result.Ok, PlayerId = player.Id });
    }

    private void OnPlayerDisconnected(Player player)
    {
        if (player.Room != null)
            LeaveRoom(player, EliminateReason.Disconnected);

        _players.Remove(player.Id);
    }

    private void OnSetNickname(Player player, SetNicknameReq req)
    {
        string nickname = req.Nickname?.Trim() ?? "";
        if (nickname.Length is 0 or > NicknameMaxLength)
        {
            player.Send(new SetNicknameRes { Result = Result.InvalidNickname });
            return;
        }

        player.Nickname = nickname;
        player.Send(new SetNicknameRes { Result = Result.Ok });
        player.Room?.BroadcastState();
    }

    // ------------------------------------------------------------------
    // 방 조회 / 생성 / 입장 / 퇴장 / 삭제
    // ------------------------------------------------------------------

    private void OnRoomList(Player player, RoomListReq req)
    {
        int offset = Math.Max(0, req.Offset);
        player.Send(new RoomListRes
        {
            Result = Result.Ok,
            TotalCount = _rooms.Count,
            Rooms = _rooms.Values.Skip(offset).Take(RoomListRes.PageSize).Select(r => r.ToSummary()).ToArray(),
        });
    }

    private void OnCreateRoom(Player player, CreateRoomReq req)
    {
        Result result = ValidateCreateRoom(player, req, out string name, out string? password);
        if (result != Result.Ok)
        {
            player.Send(new CreateRoomRes { Result = result });
            return;
        }

        var room = new Room(++_nextRoomId, name, req.MaxPlayers, req.MafiaCount, req.PoliceCount,
            req.DoctorCount, password, owner: player, this);
        _rooms.Add(room.Id, room);
        player.Room = room;

        player.Send(new CreateRoomRes { Result = Result.Ok, RoomId = room.Id });
        room.BroadcastState();
    }

    private static Result ValidateCreateRoom(Player player, CreateRoomReq req, out string name, out string? password)
    {
        name = req.RoomName?.Trim() ?? "";
        password = Room.NormalizePassword(req.Password);

        if (player.Nickname == null) return Result.NicknameRequired;
        if (player.Room != null) return Result.AlreadyInRoom;
        if (name.Length is 0 or > Room.NameMaxLength) return Result.InvalidRoomName;
        if (!Room.ValidateSettings(req.MaxPlayers, req.MafiaCount, req.PoliceCount, req.DoctorCount))
            return Result.InvalidRoomSettings;
        if (password is { Length: > Room.PasswordMaxLength }) return Result.InvalidPassword;
        return Result.Ok;
    }

    private void OnJoinRoom(Player player, JoinRoomReq req)
    {
        Result result;
        if (player.Nickname == null) result = Result.NicknameRequired;
        else if (player.Room != null) result = Result.AlreadyInRoom;
        else if (!_rooms.TryGetValue(req.RoomId, out var room)) result = Result.RoomNotFound;
        else if (room.IsPlaying) result = Result.GameInProgress;
        else if (!room.CheckPassword(req.Password)) result = Result.WrongPassword;
        else if (room.IsFull) result = Result.RoomFull;
        else
        {
            room.AddMember(player);
            player.Room = room;
            player.Send(new JoinRoomRes { Result = Result.Ok, RoomId = room.Id });
            room.BroadcastState();
            return;
        }

        player.Send(new JoinRoomRes { Result = result, RoomId = req.RoomId });
    }

    private void OnLeaveRoom(Player player, LeaveRoomReq req)
    {
        if (player.Room is not { } room || room.Id != req.RoomId)
        {
            player.Send(new LeaveRoomRes { Result = Result.NotInRoom });
            return;
        }

        LeaveRoom(player, EliminateReason.Left);
        player.Send(new LeaveRoomRes { Result = Result.Ok });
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

    private void OnDeleteRoom(Player player, DeleteRoomReq req)
    {
        Result result;
        if (player.Room is not { } room || room.Id != req.RoomId) result = Result.NotInRoom;
        else if (room.Owner != player) result = Result.NotOwner;
        else if (room.IsPlaying) result = Result.GameInProgress;
        else
        {
            var notify = new RoomDeletedNotify { RoomId = room.Id };
            foreach (var member in room.RemoveAllMembers())
            {
                member.Room = null;
                if (member != player)
                    member.Send(notify);
            }

            _rooms.Remove(room.Id);
            result = Result.Ok;
        }

        player.Send(new DeleteRoomRes { Result = result });
    }

    // ------------------------------------------------------------------
    // 대기실: 준비 / 시작 / 강퇴 / 채팅
    // ------------------------------------------------------------------

    private void OnReady(Player player, ReadyReq req)
    {
        Result result;
        if (player.Room is not { } room) result = Result.NotInRoom;
        else if (room.IsPlaying) result = Result.GameInProgress;
        else if (room.Owner == player) result = Result.InvalidState; // 방장은 준비 대상이 아님
        else
        {
            room.SetReady(player, req.IsReady);
            player.Send(new ReadyRes { Result = Result.Ok });
            room.BroadcastState();
            return;
        }

        player.Send(new ReadyRes { Result = result });
    }

    private void OnStartGame(Player player, StartGameReq req)
    {
        Result result;
        if (player.Room is not { } room || room.Id != req.RoomId) result = Result.NotInRoom;
        else if (room.Owner != player) result = Result.NotOwner;
        else if (room.IsPlaying) result = Result.GameInProgress;
        else if ((result = room.CanStart()) == Result.Ok)
        {
            room.IsPlaying = true;
            room.Post(new RoomEvent.StartGame(room.SnapshotPlayers()));
            player.Send(new StartGameRes { Result = Result.Ok });
            room.BroadcastState();
            return;
        }

        player.Send(new StartGameRes { Result = result });
    }

    private void OnKick(Player player, KickReq req)
    {
        Result result;
        if (player.Room is not { } room) result = Result.NotInRoom;
        else if (room.Owner != player) result = Result.NotOwner;
        else if (room.IsPlaying) result = Result.GameInProgress;
        else if (req.TargetPlayerId == player.Id) result = Result.CannotKickSelf;
        else if (room.FindMember(req.TargetPlayerId) is not { } target) result = Result.TargetNotFound;
        else
        {
            room.RemoveMember(target);
            target.Room = null;
            target.Send(new KickedNotify { RoomId = room.Id });
            player.Send(new KickRes { Result = Result.Ok });
            room.BroadcastState();
            return;
        }

        player.Send(new KickRes { Result = result });
    }

    private void OnChat(Player player, ChatReq req)
    {
        // 응답 패킷이 없으므로 잘못된 채팅은 조용히 버린다.
        string message = req.Message?.Trim() ?? "";
        if (player.Room is not { } room || message.Length is 0 or > ChatMaxLength)
            return;

        // TODO: 게임 중 채팅 제한 (밤 페이즈, 탈락자 등) 규칙
        room.Broadcast(new ChatNotify { PlayerId = player.Id, Nickname = player.Nickname ?? "", Message = message });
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
