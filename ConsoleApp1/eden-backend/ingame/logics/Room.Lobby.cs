using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Core.Dto.Response;
using EdenBackend.Core.Sockets;
using EdenBackend.OutGame;
using EdenBackend.Players;

namespace EdenBackend.InGame;

/// <summary>
/// 대기실 처리 (입장, 퇴장, 준비, 시작, 강퇴, 제거, 채팅)와 게임으로의 연결. 모두 방 액터에서 실행된다.
///
/// 순서 규칙: OutGame 에 알릴 것(소속 해제, 방 닫힘)을 먼저 Post 하고, 클라 응답은 그 뒤에 보낸다.
/// 클라가 응답을 받고 곧바로 다음 요청(다른 방 참가, 목록 조회)을 보내도 OutGame 이 이미 반영한 상태가 되게 하기 위함.
/// </summary>
public sealed partial class Room
{
    private const int ChatMaxLength = 200;

    private void OnCreated()
    {
        _owner.Send(new CreateRoomResponse { result = Result.Ok, roomId = Id });
        BroadcastState();
    }

    private void OnJoin(Player player, uint joinId, MemberProfile profile, string? password)
    {
        Result result;
        if (Closed) result = Result.RoomNotFound;
        else if (FindMember(player) != null) result = Result.AlreadyInRoom;
        else if (IsPlaying) result = Result.GameInProgress;
        else if (!CheckPassword(password)) result = Result.WrongPassword;
        else if (_members.Count >= MaxPlayers) result = Result.RoomFull;
        else
        {
            _members.Add(new Member(player, joinId, profile));
            player.Send(new JoinRoomResponse { result = Result.Ok, roomId = Id });
            BroadcastState();
            return;
        }

        // OutGame 이 미리 걸어 둔 방 소속(player.Room)을 해제하도록 알린 뒤 응답한다.
        _outGame.Post(new OutGameEvent.JoinRejected(player, joinId));
        player.Send(new JoinRoomResponse { result = result, roomId = Id });
    }

    /// <summary>
    /// 퇴장. 방장이면 가장 먼저 들어온 사람에게 위임하고, 아무도 없으면 방을 닫는다.
    /// 게임 중이면 탈락 처리한다. (player.Room 은 OutGame 이 이미 해제함)
    /// </summary>
    private void OnLeave(Player player, EliminateReason reason, bool respond)
    {
        var member = FindMember(player);
        if (member == null)
        {
            if (respond)
                player.Send(new ExitRoomResponse { result = Result.NotInRoom });
            return;
        }

        RemoveMember(member);

        if (_members.Count == 0)
        {
            Close();
            if (respond)
                player.Send(new ExitRoomResponse { result = Result.Ok });
            return;
        }

        if (respond)
            player.Send(new ExitRoomResponse { result = Result.Ok });

        if (_game != null)
        {
            _game.Eliminate(player, reason);
            if (_game == null)
                return; // 탈락으로 게임이 끝났으면 OnGameEnded 가 이미 상태를 보냄
        }

        BroadcastState();
    }

    private void RemoveMember(Member member)
    {
        _members.Remove(member);
        if (_owner == member.Player && _members.Count > 0)
        {
            _owner = _members[0].Player;
            _members[0].IsReady = false; // 방장은 준비 대상이 아님
        }
    }

    private void OnProfileChanged(Player player, MemberProfile profile)
    {
        if (FindMember(player) is not { } member)
            return;

        member.Profile = profile;
        BroadcastState();
    }

    // ------------------------------------------------------------------
    // 패킷
    // ------------------------------------------------------------------

    private void OnPlayerPacket(Player player, IPacket packet)
    {
        if (FindMember(player) is not { } member)
        {
            // 강퇴/퇴장 직후 도착한 요청 등
            if (MakeFailure(packet, Result.NotInRoom) is { } failure)
                player.Send(failure);
            return;
        }

        switch (packet)
        {
            case ReadyRequest req: OnReady(member, req); break;
            case StartGameRequest req: OnStartGame(player, req); break;
            case KickRequest req: OnKick(player, req); break;
            case RemoveRoomRequest req: OnRemoveRoom(player, req); break;
            case ChatRequest req: OnChat(member, req); break;
            case SynchronizeStateRequest: OnSynchronizeState(player); break;
            default: _game?.OnPacket(player, packet); break; // 게임 행동. 대기 중이면 버림
        }
    }

    private void OnReady(Member member, ReadyRequest req)
    {
        Result result;
        if (IsPlaying) result = Result.GameInProgress;
        else if (member.Player == _owner) result = Result.InvalidState; // 방장은 준비 대상이 아님
        else
        {
            member.IsReady = req.isReady;
            member.Player.Send(new ReadyResponse { result = Result.Ok });
            BroadcastState();
            return;
        }

        member.Player.Send(new ReadyResponse { result = result });
    }

    private void OnStartGame(Player player, StartGameRequest req)
    {
        Result result;
        if (req.roomId != Id) result = Result.NotInRoom;
        else if (player != _owner) result = Result.NotOwner;
        else if (IsPlaying) result = Result.GameInProgress;
        else if ((result = CanStart()) == Result.Ok)
        {
            player.Send(new StartGameResponse { result = Result.Ok });
            StartGame();
            return;
        }

        player.Send(new StartGameResponse { result = result });
    }

    /// <summary>시작 조건: 인원 >= 6, 직업 수 <= 인원, 방장 제외 전원 준비.</summary>
    private Result CanStart()
    {
        if (_members.Count < MinPlayers) return Result.NotEnoughPlayers;
        if (MafiaCount + PoliceCount + DoctorCount > _members.Count) return Result.NotEnoughPlayers;
        if (_members.Exists(m => m.Player != _owner && !m.IsReady)) return Result.NotAllReady;
        return Result.Ok;
    }

    /// <summary>게임을 새로 만들어 시작한다. 시작 알림 → 방 상태 → 첫 라운드 순으로 보낸다.</summary>
    private void StartGame()
    {
        _game = new Game(this, _members.Select(m => m.Player), _cardManager);

        Broadcast(new GameStartedNotification
        {
            roomId = Id,
            playerIds = _members.Select(m => m.Player.Id).ToArray(),
        });
        BroadcastState();

        _game.Start();
    }

    /// <summary>게임이 끝나면 Game 이 호출한다. 같은 멤버로 대기실로 돌아가고 준비는 초기화한다.</summary>
    internal void OnGameEnded()
    {
        _game = null;
        foreach (var member in _members)
            member.IsReady = false;

        BroadcastState();
    }

    /// <summary>대기 중에도 답한다. 클라가 게임 종료를 놓쳤으면 game = null 로 알 수 있다.</summary>
    private void OnSynchronizeState(Player player)
    {
        player.Send(ToStateNotification());
        player.Send(new SynchronizeStateResponse
        {
            result = Result.Ok,
            game = _game?.MakeState(player.Id),
        });
    }

    private void OnKick(Player player, KickRequest req)
    {
        Result result;
        if (player != _owner) result = Result.NotOwner;
        else if (IsPlaying) result = Result.GameInProgress;
        else if (req.targetPlayerId == player.Id) result = Result.CannotKickSelf;
        else if (FindMember(req.targetPlayerId) is not { } target) result = Result.TargetNotFound;
        else
        {
            RemoveMember(target);
            _outGame.Post(new OutGameEvent.MemberRemoved(target.Player, target.JoinId));
            target.Player.Send(new KickedNotification { roomId = Id });
            player.Send(new KickResponse { result = Result.Ok });
            BroadcastState();
            return;
        }

        player.Send(new KickResponse { result = result });
    }

    private void OnRemoveRoom(Player player, RemoveRoomRequest req)
    {
        Result result;
        if (req.roomId != Id) result = Result.NotInRoom;
        else if (player != _owner) result = Result.NotOwner;
        else if (IsPlaying) result = Result.GameInProgress;
        else
        {
            var others = _members.Select(m => m.Player).Where(p => p != player).ToArray();
            Close();

            var notify = new RoomRemovedNotification { roomId = Id };
            foreach (var other in others)
                other.Send(notify);
            player.Send(new RemoveRoomResponse { result = Result.Ok });
            return;
        }

        player.Send(new RemoveRoomResponse { result = result });
    }

    private void OnChat(Member member, ChatRequest req)
    {
        // 응답 패킷이 없으므로 잘못된 채팅은 조용히 버린다. (빈 메시지는 Validate 에서 걸러짐)
        string message = req.message.Trim();
        if (message.Length > ChatMaxLength)
            return;

        var channel = ChatChannel.All; // 대기실
        if (_game != null && !_game.TryChat(member.Player.Id, message, out channel))
            return; // 지금은 채팅할 수 없음

        var notify = new ChatNotification
        {
            channel = channel,
            playerId = member.Player.Id,
            nickname = member.Profile.Nickname,
            message = message,
        };
        foreach (var m in _members)
            if (_game == null || _game.CanReceiveChat(m.Player.Id, channel))
                m.Player.Send(notify);
    }
}
