using System.Diagnostics.CodeAnalysis;
using EdenBackend.Card;
using EdenBackend.InGame.Utils;
using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Core.Dto.Response;
using EdenBackend.Core.Sockets;
using EdenBackend.Players;

namespace EdenBackend.InGame;

/// <summary>
/// 방 게임 진행. 모두 방 액터(스레드풀, 한 번에 한 스레드)에서 실행된다. 블로킹 호출 금지.
///
/// 상태 전환: 대기 → 진행(StartGame) → 종료(EndGame) → 대기 (같은 멤버, 준비 초기화)
/// 진행 중에는 입장이 막혀 있으므로 "현재 멤버 = 아직 방에 남은 참가자" 이다.
///
/// 게임 진행은 루프가 아니라 체인이다. 각 단계는 할 일을 하고 다음 단계를 예약(또는 호출)한 뒤 바로 끝난다.
/// (액터 안에서 기다리면 그 방의 틱/패킷이 전부 멈춘다)
///
///   StartRound → (3초) → StartMorning → NextTurn ⇄ (20초 or EndTurn) → EndMorning
///                    ↑                                           ↓
///                    │                                       StartNight
///                    │                                           ↓ (15초 or 전원 제출)
///                    └──── (4초) 사이클 &lt; 3 ──────────── EndNight
///                                                  사이클 == 3 → (4초) → SettleRound → 우승자 있음? EndGame : (8초) → StartRound
///
/// 괄호 안의 시간은 클라가 결과 연출을 보여 주는 쉬는 시간이다. 그동안 _phase 는 None 이라 게임 행동을 받지 않는다.
/// </summary>
public sealed partial class Room
{
    // ---- 게임 진행 설정 ----
    private const int NightSeconds = 15;
    private const int TurnSeconds = 20;
    private const int CyclesPerRound = 3; // 아침-밤 3번 = 1라운드
    private const int RoundIntroSeconds = 3;  // 라운드 시작 → 첫 아침 (직업 공개, 게임 시작 시에는 씬 전환)
    private const int NightResultSeconds = 4; // 밤 결과 → 다음 아침 / 정산
    private const int RoundResultSeconds = 8; // 정산 결과 → 다음 라운드

    private readonly InGameTickManager _tickManager = new(); // 지연 실행 (페이즈 타이머 등). 방 액터 전용

    // ---- 게임 상태 (방 액터 전용) ----
    private readonly HashSet<uint> _remainingPlayerIds = new(); // 게임에 남아 있는 참가자 (퇴장 = 탈락)
    private readonly Dictionary<uint, InGamePlayer> _gamePlayers = new(); // 게임 시작 시 생성, 종료 / 퇴장 시 버림
    private int _day;   // 0:1일차 낮, 1:1일차 밤, 2:2일차 낮, 3:2일차 밤 . . .
    private int _round;        // 현재 라운드 (1부터)
    private int _cycle;        // 라운드 안의 아침-밤 사이클 (1 ~ CyclesPerRound)
    private int _startSeat;    // 다음 아침에 첫 턴을 받을 자리 (_seatOrder 인덱스). 게임 시작 시 무작위, 이후 아침마다 한 칸씩 회전
    private GamePhase _phase;
    private InGameTickManager.Handle? _phaseTimer; // 현재 페이즈/턴 제한 시간. 일찍 끝나면 취소한다.

    private readonly List<uint> _seatOrder = new(); // 게임 시작 시 멤버 순서 (자리)
    private readonly List<uint> _turnOrder = new(); // 이번 아침 턴 순서
    private int _turnIndex;
    private readonly HashSet<uint> _nightActedPlayerIds = new(); // 이번 밤에 행동을 마친(카드 제출 / 미제출 선언 / 경찰 조사) 플레이어

    // 카드 생성기·인스턴스 ID 는 방마다 따로 둔다. 방이 생성될 때 새로 만들어진다.
    private readonly CardManager _cardManager = new();

    private void StartGame()
    {
        _day = -1; // 첫 StartMorning 에서 0 (1일차 낮)
        _round = 0;
        _isPlaying = true;
        _remainingPlayerIds.Clear();
        _seatOrder.Clear();
        _gamePlayers.Clear();
        foreach (var member in _members)
        {
            _remainingPlayerIds.Add(member.Player.Id);
            _seatOrder.Add(member.Player.Id);
            _gamePlayers[member.Player.Id] = new InGamePlayer(member.Player);
        }
        _startSeat = Random.Shared.Next(_seatOrder.Count); // 자리는 입장 순서라, 0 으로 두면 항상 방장이 첫 턴이 된다

        Broadcast(new GameStartedNotification
        {
            roomId = Id,
            playerIds = _members.Select(m => m.Player.Id).ToArray(),
        });
        BroadcastState();

        StartRound();
    }

    // ------------------------------------------------------------------
    // 라운드 / 페이즈 체인
    // ------------------------------------------------------------------

    private void StartRound()
    {
        _round++;
        _cycle = 0;

        // 체력 회복: 라운드마다 최대 체력(5 - 기절 횟수, 최소 1)으로 되돌린다. 안 하면 지난 라운드 기절자가 계속 턴을 건너뛴다.
        foreach (var gp in _gamePlayers.Values)
            gp.ResetHpToMax();
        Broadcast(new RoundStartedNotification { round = (uint)_round, hps = MakeHps() });
        DealRoundHands(); // logics/Room.Hand.cs (손패를 비우고 시작 장수 지급)

        AssignRoundJobs();
        AssignRoundQuests(); // logics/Room.Quest.cs (직업 배정 뒤에 와야 진영에 맞는 퀘스트가 배정됨)

        SetPhaseTimer(RoundIntroSeconds, StartMorning); // 사이클은 아침 → 밤
    }

    /// <summary>알림에 담을 전원의 현재 체력.</summary>
    private PlayerHp[] MakeHps() =>
        _gamePlayers.Values.Select(gp => new PlayerHp { playerId = gp.Id, hp = (uint)gp.Hp }).ToArray();

    /// <summary>패킷에 담을 전원의 누적 점수.</summary>
    private PlayerScore[] MakeScores() =>
        _gamePlayers.Values.Select(gp => new PlayerScore { playerId = gp.Id, score = (uint)gp.Score }).ToArray();

    /// <summary>라운드마다 직업을 새로 배정하고 본인에게만 알린다. 마피아에게는 마피아 동료도 알린다.</summary>
    private void AssignRoundJobs()
    {
        var jobs = JobAssigner.Assign(_gamePlayers.Keys, MafiaCount, PoliceCount, DoctorCount, Random.Shared);
        foreach (var (id, job) in jobs)
            _gamePlayers[id].Job = job;

        foreach (var gp in _gamePlayers.Values)
        {
            gp.Send(new JobAssignedNotification
            {
                round = (uint)_round,
                job = gp.Job!.Value,
                mafiaPlayerIds = VisibleMafiaIds(gp),
            });
        }
    }

    /// <summary>이 플레이어가 알 수 있는 마피아. 마피아면 본인 포함 전원, 아니면 빈 배열.</summary>
    private uint[] VisibleMafiaIds(InGamePlayer viewer) =>
        viewer.Job == PlayerJob.MAFIA
            ? _gamePlayers.Values.Where(gp => gp.Job == PlayerJob.MAFIA).Select(gp => gp.Id).ToArray()
            : [];

    private void StartNight()
    {
        _day++;
        _phase = GamePhase.Night;
        _nightActedPlayerIds.Clear();
        _nightCards.Clear();

        Broadcast(new NightStartedNotification
        {
            round = (uint)_round,
            cycle = (uint)_cycle,
            timeLimitSeconds = NightSeconds,
        });
        SetPhaseTimer(NightSeconds, EndNight);
    }

    /// <summary>제한 시간이 지났거나 전원이 제출하면 호출된다.</summary>
    private void EndNight()
    {
        if (_phase != GamePhase.Night)
            return;

        CancelPhaseTimer();

        ResolveNight(); // logics/Room.Night.cs (제출된 카드 동시 처리, 기절 판정, 결과 공개)

        _phase = GamePhase.None;

        // 밤이 사이클의 끝이다. 3번째 밤이 끝나면 정산 (마지막 밤의 기절까지 승패에 반영된다)
        SetPhaseTimer(NightResultSeconds, _cycle < CyclesPerRound ? StartMorning : SettleRound);
    }

    private void StartMorning()
    {
        _cycle++;
        _day++;
        _phase = GamePhase.Morning;

        foreach (var gp in _gamePlayers.Values)
            gp.GuardCount = 0; // 쓰이지 않은 밤 방어는 그 밤에만 유효하다

        // 매 아침 시작 자리를 한 칸씩 회전한다. 게임에서 나간 플레이어는 빼고, 기절자는 NextTurn 에서 건너뛴다.
        _turnOrder.Clear();
        int seats = _seatOrder.Count;
        for (int i = 0; i < seats; i++)
        {
            uint id = _seatOrder[(_startSeat + i) % seats];
            if (_remainingPlayerIds.Contains(id))
                _turnOrder.Add(id);
        }
        _startSeat = (_startSeat + 1) % seats;
        _turnIndex = -1;

        Broadcast(new MorningStartedNotification
        {
            round = (uint)_round,
            cycle = (uint)_cycle,
            turnOrder = _turnOrder.Where(CanTakeTurn).ToArray(), // 기절자는 턴이 없으므로 빼고 알린다
        });
        NextTurn();
    }

    /// <summary>현재 턴을 끝내고 다음 사람에게 넘긴다. 제한 시간이 지났거나 EndTurn / 퇴장 시 호출된다.</summary>
    private void NextTurn()
    {
        if (_phase != GamePhase.Morning)
            return;

        CancelPhaseTimer();
        DiscardOverflowRandomly(); // logics/Room.Hand.cs (넘기기 전 손패 초과분 정리)

        while (++_turnIndex < _turnOrder.Count)
        {
            if (!CanTakeTurn(_turnOrder[_turnIndex]))
                continue;

            uint turnPlayerId = _turnOrder[_turnIndex];
            // 턴 시작을 먼저 알리고 드로우한다. (클라는 턴 표시 후 손패 갱신을 받는다)
            Broadcast(new TurnStartedNotification
            {
                playerId = turnPlayerId,
                timeLimitSeconds = TurnSeconds,
            });
            DrawTurnCards(turnPlayerId); // logics/Room.Hand.cs (턴 시작 드로우)
            SetPhaseTimer(TurnSeconds, NextTurn);
            return;
        }

        EndMorning();
    }

    private void EndMorning()
    {
        _phase = GamePhase.None;
        StartNight(); // 아침 다음은 항상 같은 사이클의 밤
    }

    /// <summary>아침-밤 3사이클이 끝나면 실행된다. 라운드 중 승부가 나도 3사이클을 다 돈 뒤 여기서 판정한다.</summary>
    private void SettleRound()
    {
        _phase = GamePhase.None;

        // logics/Room.Quest.cs - 메인퀘 승패 + 서브퀘 + 팀 보너스 적용, 결과 공개, 우승 판정 (GameWinnerJudge)
        var winners = SettleRoundScores();
        if (winners.Length > 0)
        {
            EndGame(winners);
            return;
        }

        SetPhaseTimer(RoundResultSeconds, StartRound);
    }

    /// <summary>턴을 받을 수 있는지. 게임에서 나갔거나 기절(체력 0)했으면 건너뛴다.</summary>
    private bool CanTakeTurn(uint playerId) =>
        _gamePlayers.TryGetValue(playerId, out var gp) && gp.IsStanding;

    /// <summary>
    /// 카드의 대상을 검사한다. 아침과 밤에 공통으로 쓴다. 잘못된 대상이면 false.
    /// 공격 / 약탈은 서 있는 다른 플레이어, 회복은 서 있는 플레이어(자신 포함)가 대상이다.
    /// 방어 / 보급은 대상이 없으며(0), 다른 값이 들어 있어도 무시한다. (target = null)
    /// </summary>
    private bool TryGetCardTarget(InGamePlayer user, BaseCard card, uint targetId, out InGamePlayer? target)
    {
        target = null;
        if (card.CardType is CardType.Defense or CardType.Distribution)
            return true;

        return TryGetStandingTarget(user, targetId, allowSelf: card.CardType == CardType.Heal, out target);
    }

    /// <summary>서 있는 플레이어를 대상으로 찾는다. 게임에 없거나, 기절했거나, allowSelf 가 아닌데 자신이면 false.</summary>
    private bool TryGetStandingTarget(InGamePlayer user, uint targetId, bool allowSelf, [NotNullWhen(true)] out InGamePlayer? target) =>
        _gamePlayers.TryGetValue(targetId, out target) && target.IsStanding && (allowSelf || target != user);

    /// <summary>아침에 지금 턴인 플레이어. 아침이 아니면 null.</summary>
    private uint? CurrentTurnPlayerId =>
        _phase == GamePhase.Morning && _turnIndex >= 0 && _turnIndex < _turnOrder.Count ? _turnOrder[_turnIndex] : null;

    /// <summary>밤에 제출해야 하는 사람이 전부 제출했으면 밤을 일찍 끝낸다.</summary>
    private void EndNightIfAllSubmitted()
    {
        // 기절한 플레이어는 제출 대상이 아니다.
        if (_phase == GamePhase.Night && _gamePlayers.Values.Where(gp => gp.IsStanding).All(gp => _nightActedPlayerIds.Contains(gp.Id)))
            EndNight();
    }

    private void SetPhaseTimer(int seconds, Action onTimeout)
    {
        CancelPhaseTimer();
        _phaseTimer = _tickManager.Invoke(seconds, onTimeout);
    }

    private void CancelPhaseTimer()
    {
        _phaseTimer?.Cancel();
        _phaseTimer = null;
    }

    // ------------------------------------------------------------------
    // 탈락 / 종료
    // ------------------------------------------------------------------

    private void Eliminate(Player player, EliminateReason reason)
    {
        if (!_isPlaying || !_remainingPlayerIds.Remove(player.Id))
            return;

        // 퇴장한 플레이어의 퀘스트는 해제한다. (이 플레이어를 대상으로 한 다른 퀘스트는 달성 불가 → 실패)
        if (_gamePlayers.Remove(player.Id, out var gp))
            gp.ClearQuests();

        // TODO: 탈락자의 손패/직업 처리
        Broadcast(new PlayerEliminatedNotification { playerId = player.Id, reason = reason });
        CheckGameEnd();
        if (!_isPlaying)
            return;

        DropPendingAttackOf(player.Id); // logics/Room.Morning.cs

        // 진행 중이던 페이즈가 이 플레이어를 기다리고 있으면 넘긴다.
        if (CurrentTurnPlayerId == player.Id)
            NextTurn();
        else
            EndNightIfAllSubmitted();
    }

    /// <summary>
    /// 퇴장으로 게임을 이어갈 수 없으면 중단한다. (정상 종료는 SettleRound 의 우승 판정)
    /// 라운드 도중이라 정산하지 않고, 우승자 없이 지금까지의 누적 점수만 공개한다.
    /// </summary>
    private void CheckGameEnd()
    {
        if (_remainingPlayerIds.Count < MinPlayersToContinue)
            EndGame([]);
    }

    /// <summary>게임 중 퇴장으로 남은 참가자가 이보다 적으면 게임을 중단한다. [임시] 혼자 남으면 진행 불가</summary>
    private const int MinPlayersToContinue = 2;

    /// <param name="winnerIds">우승자. 퇴장으로 중단되면 빈 배열</param>
    private void EndGame(uint[] winnerIds)
    {
        Broadcast(new GameEndedNotification
        {
            roomId = Id,
            winnerIds = winnerIds,
            scores = MakeScores(),
        });

        _tickManager.Clear(); // 진행 중이던 페이즈 타이머 등 취소
        _phaseTimer = null;
        _pendingAttack = null;
        _phase = GamePhase.None;
        _isPlaying = false;
        _remainingPlayerIds.Clear();
        foreach (var gp in _gamePlayers.Values)
            gp.ClearQuests(); // 정산 없이 끝난 경우(퇴장) 퀘스트 구독 해제
        _gamePlayers.Clear();
        foreach (var member in _members)
            member.IsReady = false;

        BroadcastState();
    }

    // 매 틱마다 호출되는 함수
    // 틱은 1초로 고정합니다.
    private void OnTick()
    {
        _tickManager.Tick();
    }

    // ------------------------------------------------------------------
    // InGame 패킷 (멤버 확인은 Room.Lobby.cs 의 OnPlayerPacket 에서 끝남)
    // ------------------------------------------------------------------

    private void OnGamePacket(Player player, IPacket packet)
    {
        // 재동기화는 대기 중에도, 탈락자(관전)도 가능
        if (packet is SynchronizeStateRequest)
        {
            OnSynchronizeState(player); // logics/Room.Sync.cs
            return;
        }

        if (!_isPlaying)
            return; // 대기 중 게임 행동은 버림

        if (!_remainingPlayerIds.Contains(player.Id))
            return; // 탈락자의 행동은 버림

        switch (packet)
        {
            case UseCardMorningRequest req: OnUseCardMorning(player, req); break; // logics/Room.Morning.cs
            case GuardAttackMorningRequest req: OnGuardAttackMorning(player, req); break; // logics/Room.Morning.cs
            case EndTurnRequest: OnEndTurn(player); break;
            case DiscardCardRequest req: OnDiscardCard(player, req); break;
            case UseCardNightRequest req: OnUseCardNight(player, req); break; // logics/Room.Night.cs
            case UseNoCardNightRequest: OnUseNoCardNight(player); break;
            case UsePoliceActiveRequest req: OnUsePoliceActive(player, req); break; // logics/Room.Night.cs
            default:
                Console.WriteLine($"[Room {Id}] ignored {packet.GetType().Name} from {player}");
                break;
        }
    }

    private void OnEndTurn(Player player)
    {
        if (CurrentTurnPlayerId != player.Id)
            return; // 자기 턴이 아님

        if (_awaitingDiscard || _pendingAttack != null)
            return; // 이미 버리기 / 공격 결과를 기다리는 중
        if (_gamePlayers.TryGetValue(player.Id, out var gp) && RequireDiscardIfOverflow(gp))
            return; // 손패 초과 - 버리면 턴이 넘어간다 (logics/Room.Hand.cs)

        NextTurn();
    }

    private void OnUseNoCardNight(Player player)
    {
        if (_phase != GamePhase.Night || _nightActedPlayerIds.Contains(player.Id))
            return; // 밤이 아니거나 이미 제출함
        if (!_gamePlayers.TryGetValue(player.Id, out var gp) || !gp.IsStanding)
            return; // 기절함 (기절자는 밤 제출 대상이 아니다)

        _nightActedPlayerIds.Add(player.Id);
        gp.RaiseNightSubmit(0);

        EndNightIfAllSubmitted();
    }
}
