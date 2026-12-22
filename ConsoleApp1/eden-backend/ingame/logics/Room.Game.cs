using System.Collections.Concurrent;
using EdenBackend.Card;
using EdenBackend.Card.Interfaces;
using EdenBackend.InGame.Utils;
using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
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
///   StartRound → StartMorning → NextTurn ⇄ (20초 or EndTurn) → EndMorning
///                    ↑                                           ↓
///                    │                                       StartNight
///                    │                                           ↓ (15초 or 전원 제출)
///                    └──────── 사이클 &lt; 3 ──────────────── EndNight
///                                                  사이클 == 3 → SettleRound → 우승자 있음? EndGame : StartRound
/// </summary>
public sealed partial class Room
{
    // ---- 게임 진행 설정 ----
    private const int NightSeconds = 15;
    private const int TurnSeconds = 20;
    private const int CyclesPerRound = 3; // 아침-밤 3번 = 1라운드

    private enum Phase { None, Night, Morning }

    private readonly InGameTickManager _tickManager = new(); // 지연 실행 (페이즈 타이머 등). 방 액터 전용

    // ---- 게임 상태 (방 액터 전용) ----
    private readonly HashSet<uint> _alive = new(); // 게임에 남아 있는 참가자 (퇴장 = 탈락)
    private readonly Dictionary<uint, InGamePlayer> _gamePlayers = new(); // 게임 시작 시 생성, 종료 / 퇴장 시 버림
    private int _day;   // 0:1일차 낮, 1:1일차 밤, 2:2일차 낮, 3:2일차 밤 . . .
    private int _round;        // 현재 라운드 (1부터)
    private int _cycle;        // 라운드 안의 아침-밤 사이클 (1 ~ CyclesPerRound)
    private int _startSeat;    // 다음 아침에 첫 턴을 받을 자리 (_seatOrder 인덱스). 게임 시작 시 무작위, 이후 아침마다 한 칸씩 회전
    private Phase _phase;
    private InGameTickManager.Handle? _phaseTimer; // 현재 페이즈/턴 제한 시간. 일찍 끝나면 취소한다.

    private readonly List<uint> _seatOrder = new(); // 게임 시작 시 멤버 순서 (자리)
    private readonly List<uint> _turnOrder = new(); // 이번 아침 턴 순서
    private int _turnIndex;
    private readonly HashSet<uint> _nightSubmitted = new(); // 이번 밤에 제출(카드 / 미제출 선언)한 플레이어

    // 카드 생성기·인스턴스 ID 는 방마다 따로 둔다. 방이 생성될 때 새로 만들어진다.
    private readonly CardManager _cardManager = new();

    private void StartGame()
    {
        _day = -1; // 첫 StartMorning 에서 0 (1일차 낮)
        _round = 0;
        _isPlaying = true;
        _alive.Clear();
        _seatOrder.Clear();
        _gamePlayers.Clear();
        foreach (var member in _members)
        {
            _alive.Add(member.Player.Id);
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

        // 체력 회복: 라운드마다 최대 체력(5 - 기절 횟수)으로 되돌린다. 안 하면 지난 라운드 기절자가 계속 턴을 건너뛴다.
        foreach (var gp in _gamePlayers.Values)
            gp.Hp = gp.MaxHp;
        DealRoundHands(); // logics/Room.Hand.cs (손패를 비우고 시작 장수 지급)

        AssignRoundJobs();
        AssignRoundQuests(); // logics/Room.Quest.cs (직업 배정 뒤에 와야 진영에 맞는 퀘스트가 배정됨)

        StartMorning(); // 사이클은 아침 → 밤
    }

    /// <summary>라운드마다 직업을 새로 배정하고 본인에게만 알린다. 마피아에게는 마피아 동료도 알린다.</summary>
    private void AssignRoundJobs()
    {
        var jobs = JobAssigner.Assign(_gamePlayers.Keys, MafiaCount, PoliceCount, DoctorCount, Random.Shared);
        foreach (var (id, job) in jobs)
            _gamePlayers[id].Job = job;

        uint[] mafiaIds = jobs.Where(kv => kv.Value == PlayerJob.MAFIA).Select(kv => kv.Key).ToArray();
        foreach (var gp in _gamePlayers.Values)
        {
            gp.Send(new JobAssignedNotification
            {
                round = (uint)_round,
                job = gp.Job!.Value,
                mafiaPlayerIds = gp.Job == PlayerJob.MAFIA ? mafiaIds : [],
            });
        }
    }

    private void StartNight()
    {
        _day++;
        _phase = Phase.Night;
        _nightSubmitted.Clear();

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
        if (_phase != Phase.Night)
            return;

        CancelPhaseTimer();

        // TODO: 밤 결과 처리 - 제출된 카드 동시 처리, 기절 판정 (기절자는 한 번에 처리 → 서브퀘 "가장 먼저 기절" 공동 달성)
        //       퀘스트 이벤트: 카드마다 RaiseCardUsed, 약탈 성공 RaiseSteal, 피해 RaiseDamage, 기절자 묶음 RaiseFaints (logics/Room.Quest.cs)

        _phase = Phase.None;

        // 밤이 사이클의 끝이다. 3번째 밤이 끝나면 정산 (마지막 밤의 기절까지 승패에 반영된다)
        if (_cycle < CyclesPerRound)
            StartMorning();
        else
            SettleRound();
    }

    private void StartMorning()
    {
        _cycle++;
        _day++;
        _phase = Phase.Morning;

        // 매 아침 시작 자리를 한 칸씩 회전한다. 게임에서 나간 플레이어는 빼고, 기절자는 NextTurn 에서 건너뛴다.
        _turnOrder.Clear();
        int seats = _seatOrder.Count;
        for (int i = 0; i < seats; i++)
        {
            uint id = _seatOrder[(_startSeat + i) % seats];
            if (_alive.Contains(id))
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
        if (_phase != Phase.Morning)
            return;

        CancelPhaseTimer();
        FinishTurnHand(); // logics/Room.Hand.cs (넘기기 전 손패 초과분 정리)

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
        _phase = Phase.None;
        StartNight(); // 아침 다음은 항상 같은 사이클의 밤
    }

    /// <summary>아침-밤 3사이클이 끝나면 실행된다. 라운드 중 승부가 나도 3사이클을 다 돈 뒤 여기서 판정한다.</summary>
    private void SettleRound()
    {
        _phase = Phase.None;

        // logics/Room.Quest.cs - 메인퀘 승패 + 서브퀘 + 팀 보너스 적용, 결과 공개, 우승 판정 (GameWinnerJudge)
        var winners = SettleRoundScores();
        if (winners.Length > 0)
        {
            EndGame(winners);
            return;
        }

        StartRound();
    }

    /// <summary>턴을 받을 수 있는지. 게임에서 나갔거나 기절(체력 0)했으면 건너뛴다.</summary>
    private bool CanTakeTurn(uint playerId) =>
        _gamePlayers.TryGetValue(playerId, out var gp) && gp.CanDo();

    /// <summary>아침에 지금 턴인 플레이어. 아침이 아니면 null.</summary>
    private uint? CurrentTurnPlayerId =>
        _phase == Phase.Morning && _turnIndex >= 0 && _turnIndex < _turnOrder.Count ? _turnOrder[_turnIndex] : null;

    /// <summary>밤에 제출해야 하는 사람이 전부 제출했으면 밤을 일찍 끝낸다.</summary>
    private void EndNightIfAllSubmitted()
    {
        // 기절한 플레이어는 제출 대상이 아니다.
        if (_phase == Phase.Night && _gamePlayers.Values.Where(gp => gp.CanDo()).All(gp => _nightSubmitted.Contains(gp.Id)))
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
        if (!_isPlaying || !_alive.Remove(player.Id))
            return;

        // 퇴장한 플레이어의 퀘스트는 해제한다. (이 플레이어를 대상으로 한 다른 퀘스트는 달성 불가 → 실패)
        if (_gamePlayers.Remove(player.Id, out var gp))
            gp.ClearQuests();

        // TODO: 탈락자의 손패/직업 처리
        Broadcast(new PlayerEliminatedNotification { playerId = player.Id, reason = reason });
        CheckGameEnd();
        if (!_isPlaying)
            return;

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
        if (_alive.Count < MinPlayersToContinue)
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
            scores = _gamePlayers.Values.Select(gp => new PlayerScore
            {
                playerId = gp.Id,
                score = (uint)gp.Score,
            }).ToArray(),
        });

        _tickManager.Clear(); // 진행 중이던 페이즈 타이머 등 취소
        _phaseTimer = null;
        _phase = Phase.None;
        _isPlaying = false;
        _alive.Clear();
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
        if (!_isPlaying)
            return; // 대기 중 게임 행동은 버림

        // 재동기화는 탈락자(관전)도 가능
        if (packet is SynchronizeStateRequest sync)
        {
            OnSynchronizeState(player, sync);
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

    private bool _IsOwnCard(InGamePlayer player, BaseCard card)
    {
        return player.Cards.Contains(card);
    }

    private void OnUseCardMorning(Player player, UseCardMorningRequest req)
    {
        if (CurrentTurnPlayerId != player.Id)
            return; // 자기 턴이 아님
        
        if (!_gamePlayers.TryGetValue(player.Id, out var gp))
        {
            return;
        }

        foreach (var cardData in req.cardDatas)
        {
            if (!_gamePlayers.TryGetValue(cardData.targetPlayerId, out var target))
            {
                continue;
            }

            var card = _cardManager.GetCardById(cardData.cardInstanceId);

            if (!_IsOwnCard(gp, card))
            {
                continue;
            }

            switch (card.CardType)
            {
                case CardType.Attack:
                    if (card is IStat and ITimeBaseStatApplier attackApplier)
                    {
                        var handle = _tickManager.Invoke(3, () =>
                        {
                            attackApplier.ApplyStat(gp, target, Time.Morning);
                        });
                        gp.AttackRemainingQueue.Enqueue(handle);

                        target.Send(new AttackGuardGuideNotification());
                    }

                    break;
                
                case CardType.Defense:
                    if (card is IDefenseEffect defenseEffect && defenseEffect.CheckEffect(gp))
                    {
                        defenseEffect.ApplyEffect(gp);
                    }
                    
                    break;
                
                case CardType.Heal:
                    if (card is IStat and ITimeBaseStatApplier healApplier)
                    {
                        healApplier.ApplyStat(gp, target, Time.Morning);
                    }

                    break;
                
                case CardType.Loot:
                    bool success = false;
                    if (card is ILootEffect lootEffect && lootEffect.CheckEffect(gp, target, _cardManager))
                    {
                        lootEffect.ApplyEffect(gp, target, _cardManager);
                        success = true;
                    }

                    if (success)
                    {
                        gp.RaiseSteal(target);
                    }

                    break;
                
                case CardType.Distribution:
                    if (card is IDistributionEffect distributionEffect &&
                        distributionEffect.CheckEffect(gp, _cardManager))
                    {
                        distributionEffect.ApplyEffect(gp, _cardManager);
                    }
                    
                    break;
            }
            
            gp.Cards.Remove(card);
            
            gp.RaiseCard(card.InstanceId);
        }
        
        NextTurn();

        // 한 요청에 여러 장(cardDatas)을 쓸 수 있다.
        // TODO: 공격이면 대상에게 방어 반응 요청 (대상별 대기 중인 공격은 하나)
    }

    private void OnGuardAttackMorning(Player player, GuardAttackMorningRequest req)
    {
        if (!_gamePlayers.TryGetValue(player.Id, out var gp))
        {
            return;
        }

        if (!gp.AttackRemainingQueue.TryDequeue(out var handle))
        {
            return;
        }

        if (!handle.IsPending)
        {
            return;
        }

        if (req.cardInstanceId is null || !req.useDefense)
        {
            var callback = handle.Take();
            handle.Cancel();

            callback?.Invoke();

            return;
        }

        var card = _cardManager.GetCardById((uint) req.cardInstanceId);
        gp.Cards.Remove(card);
        
        handle.Cancel();
        
        // TODO: 퀘스트 이벤트 - 막혀도 공격자 RaiseCardUsed, 피해 시 RaiseDamage, 기절 시 RaiseFaints([기절자]) (logics/Room.Quest.cs)
    }

    private void OnEndTurn(Player player)
    {
        if (CurrentTurnPlayerId != player.Id)
            return; // 자기 턴이 아님

        if (_awaitingDiscard)
            return; // 이미 버리기를 기다리는 중
        if (_gamePlayers.TryGetValue(player.Id, out var gp) && RequireDiscardIfOverflow(gp))
            return; // 손패 초과 - 버리면 턴이 넘어간다 (logics/Room.Hand.cs)

        NextTurn();
    }

    private void OnUseCardNight(Player player, UseCardNightRequest req)
    {
        if (_phase != Phase.Night || !_nightSubmitted.Add(player.Id))
            return; // 밤이 아니거나 이미 제출함

        // TODO: cardDatas 카드 소유 확인, 제출 카드 기록 (결과는 EndNight 에서 동시 처리)
        if (_gamePlayers.TryGetValue(player.Id, out var gp))
            gp.RaiseNightSubmit(req.cardDatas.Length);

        EndNightIfAllSubmitted();
    }

    private void OnUseNoCardNight(Player player)
    {
        if (_phase != Phase.Night || !_nightSubmitted.Add(player.Id))
            return; // 밤이 아니거나 이미 제출함

        if (_gamePlayers.TryGetValue(player.Id, out var gp))
            gp.RaiseNightSubmit(0);

        EndNightIfAllSubmitted();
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
