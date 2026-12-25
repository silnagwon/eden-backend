using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Core.Dto.Response;
using EdenBackend.Core.Sockets;
using EdenBackend.InGame;
using EdenBackend.Players;

namespace EdenBackend.OutGame;

/// <summary>
/// OutGame 패킷 처리. 모두 OutGame 스레드에서 실행된다.
///
/// OutGame 은 플레이어 단위 처리(닉네임, 커스터마이징), 방 목록, 방 생성, 방 소속(player.Room) 관리만 한다.
/// 방 안의 일(참가 판정, 준비, 시작, 강퇴, 제거)은 해당 방 액터로 넘긴다.
///
/// 검증은 두 단계로 나뉜다.
///   형식 검증 (빈 문자열, null, 범위 등) : 각 Request 의 [MemoryPackOnDeserialized] Validate.
///                                          실패하면 InvalidDataException → 연결 종료. 여기까지 오지 않는다.
///   규칙 검증 (상태, 권한, 길이 제한 등)  : OutGame / 방 액터. 실패하면 Result 로 응답한다.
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

            // 방 안의 일은 방 액터가 처리한다.
            case ReadyRequest:
            case StartGameRequest:
            case KickRequest:
            case RemoveRoomRequest:
                ForwardToRoom(player, packet);
                break;

            default:
                // 서버 → 클라 전용 패킷을 클라가 보낸 경우 등
                Console.WriteLine($"[OutGame] ignored {packet.GetType().Name} from {player}");
                break;
        }
    }

    private static void ForwardToRoom(Player player, IPacket packet)
    {
        if (player.Room is { } room)
            room.Post(new RoomEvent.PlayerPacket(player, packet));
        else if (Room.MakeFailure(packet, Result.NotInRoom) is { } failure)
            player.Send(failure);
    }

    private static MemberProfile ProfileOf(Player player) =>
        new(player.Nickname ?? "", player.ColorId, player.FaceId, player.HatId);

    // ------------------------------------------------------------------
    // 접속 / 플레이어
    // ------------------------------------------------------------------

    private void OnPlayerDisconnected(Player player)
    {
        if (player.Room is { } room)
        {
            player.Room = null;
            room.Post(new RoomEvent.Leave(player, EliminateReason.Disconnected, Respond: false));
        }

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
        player.Room?.Post(new RoomEvent.ProfileChanged(player, ProfileOf(player)));
    }

    private void OnCustomizeCharacter(Player player, CustomizeCharacterRoomRequest req)
    {
        // colorId / faceId(1~12), hatId(0~12) 범위는 Validate 에서 걸러짐.
        // 진행 여부는 방이 보내 준 요약 기준 (방 상태보다 아주 잠깐 늦을 수 있음)
        if (player.Room is { } room && _rooms.TryGetValue(room.Id, out var entry) && entry.Summary.isPlaying)
        {
            player.Send(new CustomizeCharacterResponse { result = Result.GameInProgress });
            return;
        }

        player.ColorId = req.colorId;
        player.FaceId = req.faceId;
        player.HatId = req.hatId;
        player.Send(new CustomizeCharacterResponse { result = Result.Ok });
        player.Room?.Post(new RoomEvent.ProfileChanged(player, ProfileOf(player)));
    }

    // ------------------------------------------------------------------
    // 방 목록 / 생성 / 참가 / 나가기
    // ------------------------------------------------------------------

    /// <summary>전체 목록을 40개씩 나눠 보낸다. 마지막 조각에 isLast = true.</summary>
    private void OnGetAllRoom(Player player)
    {
        const int chunkSize = 40; // 패킷 하나의 크기 제한(MaxPacketSize) 안에 들어가도록

        RoomSummary[] all = _rooms.Values.Select(e => e.Summary).ToArray();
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

        var room = new Room(++_nextRoomId, name, req.maxPlayers, req.specialRole, password,
            owner: player, ++player.JoinId, ProfileOf(player), this);

        // 첫 Post 전이라 아직 액터가 돌지 않으므로 여기서 요약을 만들어도 안전하다.
        _rooms.Add(room.Id, new RoomEntry(room, room.ToSummary()));
        player.Room = room;

        // 생성 응답과 첫 방 상태는 방 액터가 순서대로 보낸다.
        room.Post(new RoomEvent.Created());

        // 틱은 Created 뒤에 받도록 마지막에 등록한다. (먼저 등록하면 틱이 액터를 돌려 위의 ToSummary 와 겹칠 수 있다)
        _roomTimer.Register(room);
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

    /// <summary>
    /// 참가는 2단계. OutGame 이 player.Room 을 먼저 걸어 두고(중복 참가 방지) 방 액터에 넘긴다.
    /// 방이 비밀번호/정원/진행 여부를 보고 응답하며, 거절이면 JoinRejected 로 소속을 되돌린다.
    /// </summary>
    private void OnJoinRoom(Player player, JoinRoomRequest req)
    {
        Result result;
        if (player.Nickname == null) result = Result.NicknameRequired;
        else if (player.Room != null) result = Result.AlreadyInRoom;
        else if (!_rooms.TryGetValue(req.roomId, out var entry)) result = Result.RoomNotFound;
        else
        {
            player.Room = entry.Room;
            entry.Room.Post(new RoomEvent.Join(player, ++player.JoinId, ProfileOf(player), req.password));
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

        // 소속은 바로 해제하고, 응답은 방 액터가 다른 방 메시지와 순서를 맞춰 보낸다.
        player.Room = null;
        room.Post(new RoomEvent.Leave(player, EliminateReason.Left, Respond: true));
    }

    // ------------------------------------------------------------------
    // 방 액터 → OutGame
    // ------------------------------------------------------------------

    private static void ClearRoomIfSameJoin(Player player, uint joinId)
    {
        // 그 사이 나갔다가 다른 방이나 같은 방에 다시 들어갔을 수 있으므로, 같은 참가일 때만 해제
        if (player.JoinId == joinId)
            player.Room = null;
    }

    private void OnRoomSummaryChanged(Room room, RoomSummary summary)
    {
        if (_rooms.TryGetValue(room.Id, out var entry) && entry.Room == room)
            entry.Summary = summary;
    }

    private void OnRoomClosed(Room room, IReadOnlyList<Player> members)
    {
        // 닫힌 방은 이후 참가를 모두 거절하므로, 몇 번째 참가인지와 관계없이 같은 방이면 해제해도 된다.
        foreach (var member in members)
            if (member.Room == room)
                member.Room = null;

        if (_rooms.TryGetValue(room.Id, out var entry) && entry.Room == room)
            _rooms.Remove(room.Id);

        _roomTimer.Unregister(room);
    }
}
