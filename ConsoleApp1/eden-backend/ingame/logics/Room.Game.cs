using EdenBackend.Core.Dto;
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
    private readonly HashSet<int> _alive = new();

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
        foreach (var p in _participants)
            _alive.Add(p.Id);

        // TODO: 직업 배정 (MafiaCount / PoliceCount / DoctorCount), 체력, 손패 분배, 퀘스트 배정
        // TODO: 첫 라운드 / 아침 페이즈 시작, 턴 순서

        SendToParticipants(new GameStartedNotify
        {
            RoomId = Id,
            PlayerIds = _participants.Select(p => p.Id).ToArray(),
        });
    }

    private void Eliminate(Player player, EliminateReason reason)
    {
        if (!IsInGame || !_alive.Remove(player.Id))
            return;

        // TODO: 탈락자의 턴/손패/직업 처리
        SendToParticipants(new PlayerEliminatedNotify { PlayerId = player.Id, Reason = reason });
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
        SendToParticipants(new GameEndedNotify { RoomId = Id });

        _participants = null;
        _alive.Clear();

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

        // 재동기화는 탈락자(관전)도 가능
        if (packet is ResyncReq resync)
        {
            OnResync(player, resync);
            return;
        }

        if (!_alive.Contains(player.Id))
            return; // 탈락자의 행동은 버림

        switch (packet)
        {
            case MorningCardUseReq req: OnMorningCardUse(player, req); break;
            case MorningDefenseReactReq req: OnMorningDefenseReact(player, req); break;
            case EndTurnReq req: OnEndTurn(player, req); break;
            case DiscardExcessReq req: OnDiscardExcess(player, req); break;
            case NightCardSubmitReq req: OnNightCardSubmit(player, req); break;
            case NightCardSkipReq req: OnNightCardSkip(player, req); break;
            case PoliceAbilityReq req: OnPoliceAbility(player, req); break;
            default:
                Console.WriteLine($"[Room {Id}] ignored {packet.GetType().Name} from {player}");
                break;
        }
    }

    private void OnMorningCardUse(Player player, MorningCardUseReq req)
    {
        // TODO: turnId 검증, 자기 턴 확인, 카드 소유 확인
        // TODO: 카드 종류별 대상 검증 (공격/회복(자신 포함)/약탈: 대상 필요, 방어/보급: 불필요)
        // TODO: 공격이면 대상에게 방어 반응 요청 (attackId 발급)
    }

    private void OnMorningDefenseReact(Player player, MorningDefenseReactReq req)
    {
        // TODO: attackId 의 대상이 player 인지 확인, 방어 카드 소유 확인, 피해 계산
    }

    private void OnEndTurn(Player player, EndTurnReq req)
    {
        // TODO: turnId 검증, 손패 초과 시 버리기 요구, 다음 턴 / 밤 페이즈 전환
    }

    private void OnDiscardExcess(Player player, DiscardExcessReq req)
    {
        // TODO: turnId 검증, 카드 소유 및 버릴 수 검증
    }

    private void OnNightCardSubmit(Player player, NightCardSubmitReq req)
    {
        // TODO: phaseId 검증, 카드 소유 확인, 제출 기록. 전원 제출/미제출 시 밤 결과 처리
    }

    private void OnNightCardSkip(Player player, NightCardSkipReq req)
    {
        // TODO: phaseId 검증, 미제출 기록
    }

    private void OnPoliceAbility(Player player, PoliceAbilityReq req)
    {
        // TODO: 경찰 직업 확인, phaseId 검증, 소모 카드 확인, 조사 결과 전송
    }

    private void OnResync(Player player, ResyncReq req)
    {
        // TODO: lastStateVersion 이후 상태(또는 전체 스냅샷) 전송
    }
}
