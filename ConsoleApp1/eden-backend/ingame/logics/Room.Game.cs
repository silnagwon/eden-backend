using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Core.Sockets;
using EdenBackend.OutGame;
using EdenBackend.Players;

namespace EdenBackend.InGame;

/// <summary>
/// 방 게임 진행. 모두 방 액터(스레드풀, 한 번에 한 스레드)에서 실행된다.
/// 블로킹 호출 금지. 로비 상태(_members, Owner, IsPlaying)는 여기서 읽거나 쓰지 않는다.
///
/// 상태 전환: 대기(_participants == null) → 진행 → 종료 → OutGame 에 알림 → 대기
/// </summary>
public sealed partial class Room
{
    // ---- 게임 상태 (방 액터 전용) ----
    private Player[]? _participants;          // null 이면 대기 상태
    private readonly HashSet<uint> _alive = new();
    // 게임 시작 시점 닉네임 스냅샷. Player.Nickname 은 OutGame 스레드 소유라 진행 중에는 직접 읽지 않는다.
    private readonly Dictionary<uint, string> _nicknames = new();

    private const int ChatMaxLength = 200;

    private bool IsInGame => _participants != null;

    protected override void OnEvent(RoomEvent ev)
    {
        switch (ev)
        {
            case RoomEvent.StartGame e:
                OnGameStart(e.Players);
                break;

            case RoomEvent.PlayerLeft e:
                Eliminate(e.Player, e.Reason);
                break;

            case RoomEvent.PlayerPacket e:
                OnPlayerPacket(e.Player, e.Packet);
                break;
        }
    }

    // ------------------------------------------------------------------
    // 진행
    // ------------------------------------------------------------------

    private void OnGameStart(IReadOnlyList<Player> players)
    {
        if (IsInGame)
            return;

        _participants = players.ToArray();
        _alive.Clear();
        _nicknames.Clear();
        foreach (var p in _participants)
        {
            _alive.Add(p.Id);
            // OutGame 이 Post 하기 전에 쓴 값이므로 여기서 읽어도 최신 값이 보인다. (큐가 happens-before 보장)
            _nicknames[p.Id] = p.Nickname ?? "";
        }

        // TODO: 직업 배정 (MafiaCount / PoliceCount / DoctorCount), 체력, 손패 분배, 퀘스트 배정
        // TODO: 첫 라운드 / 아침 페이즈 시작, 턴 순서

        SendToParticipants(new GameStartedNotification
        {
            roomId = Id,
            playerIds = _participants.Select(p => p.Id).ToArray(),
        });
    }

    private void Eliminate(Player player, EliminateReason reason)
    {
        if (!IsInGame || !_alive.Remove(player.Id))
            return;

        // TODO: 탈락자의 턴/손패/직업 처리
        SendToParticipants(new PlayerEliminatedNotification { playerId = player.Id, reason = reason });
        CheckGameEnd();
    }

    private void CheckGameEnd()
    {
        // TODO: 실제 승패 판정 (마피아 vs 시민, 퀘스트 달성 등)
        // 임시: 생존자가 1명 이하가 되면 종료
        if (_alive.Count <= 1)
            EndGame();
    }

    private void EndGame()
    {
        SendToParticipants(new GameEndedNotification { roomId = Id });

        _participants = null;
        _alive.Clear();
        _nicknames.Clear();

        // OutGame 이 IsPlaying 해제, 준비 초기화, 방 상태 브로드캐스트를 한다.
        _outGame.Post(new OutGameEvent.GameEnded(this));
    }

    /// <summary>게임 참가자 중 아직 이 방에 있는 사람에게 보낸다.</summary>
    private void SendToParticipants(IPacket packet)
    {
        foreach (var p in _participants!)
        {
            if (p.Room == this)
                p.Send(packet);
        }
    }

    // ------------------------------------------------------------------
    // InGame 패킷
    // ------------------------------------------------------------------

    private void OnPlayerPacket(Player player, IPacket packet)
    {
        if (!IsInGame || Array.IndexOf(_participants!, player) < 0)
            return; // 게임 중이 아니거나 참가자가 아니면 버림

        // 재동기화, 채팅은 탈락자(관전)도 가능
        switch (packet)
        {
            case SynchronizeStateRequest req:
                OnSynchronizeState(player, req);
                return;
            case ChatRequest req:
                OnChat(player, req);
                return;
        }

        if (!_alive.Contains(player.Id))
            return; // 탈락자의 행동은 버림

        switch (packet)
        {
            case UseCardMorningRequest req: OnUseCardMorning(player, req); break;
            case GuardAttackMorningRequest req: OnGuardAttackMorning(player, req); break;
            case EndTurnRequest: OnEndTurn(player); break;
            case DiscardCardRequest req: OnDiscardCard(player, req); break;
            case UseCardNightRequest req: OnUseCardNight(player, req); break;
            case UseNoCardNightRequest: OnUseNoCardNight(player); break;
            case UsePoliceActiveRequest req: OnUsePoliceActive(player, req); break;
            default:
                Console.WriteLine($"[Room {Id}] ignored {packet.GetType().Name} from {player}");
                break;
        }
    }

    private void OnChat(Player player, ChatRequest req)
    {
        // 응답 패킷이 없으므로 잘못된 채팅은 조용히 버린다. (빈 메시지는 Validate 에서 걸러짐)
        string message = req.message.Trim();
        if (message.Length > ChatMaxLength)
            return;

        // TODO: 채팅 제한 규칙 (밤 페이즈, 탈락자, 마피아 전용 채팅 등)
        SendToParticipants(new ChatNotification
        {
            playerId = player.Id,
            nickname = _nicknames.GetValueOrDefault(player.Id, ""),
            message = message,
        });
    }

    private void OnUseCardMorning(Player player, UseCardMorningRequest req)
    {
        // 한 요청에 여러 장(cardDatas)을 쓸 수 있다.
        // TODO: CardData 를 서버가 지정한 카드별 사용 형식으로 받도록 조정 (카드 종류별 필요한 필드)
        // TODO: 아침 페이즈 + 자기 턴 확인
        // TODO: cardDatas 각각 카드 소유 확인, 카드 종류별 대상 검증
        //       (공격/회복(자신 포함)/약탈: 대상 필요, 방어/보급: 불필요)
        // TODO: 공격이면 대상에게 방어 반응 요청 (대상별 대기 중인 공격은 하나)
    }

    private void OnGuardAttackMorning(Player player, GuardAttackMorningRequest req)
    {
        // TODO: player 에게 대기 중인 공격이 있는지 확인, 방어 카드 소유 확인, 피해 계산
    }

    private void OnEndTurn(Player player)
    {
        // TODO: 자기 턴 확인, 손패 초과 시 버리기 요구, 다음 턴 / 밤 페이즈 전환
    }

    private void OnDiscardCard(Player player, DiscardCardRequest req)
    {
        // TODO: 자기 턴 확인, 카드 소유 및 버릴 수 검증
    }

    private void OnUseCardNight(Player player, UseCardNightRequest req)
    {
        // TODO: 밤 페이즈 확인, cardDatas 카드 소유 확인, 제출 기록. 전원 제출/미제출 시 밤 결과 처리
    }

    private void OnUseNoCardNight(Player player)
    {
        // TODO: 밤 페이즈 확인, 미제출 기록
    }

    private void OnUsePoliceActive(Player player, UsePoliceActiveRequest req)
    {
        // TODO: 경찰 직업 확인, 밤 페이즈 확인, 소모 카드 확인, 조사 결과 전송
    }

    private void OnSynchronizeState(Player player, SynchronizeStateRequest req)
    {
        // TODO: lastStateVersion 이후 상태(또는 전체 스냅샷) 전송
    }
}
