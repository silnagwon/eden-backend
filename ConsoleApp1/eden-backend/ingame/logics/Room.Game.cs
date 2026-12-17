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
/// </summary>
public sealed partial class Room
{
    private int curTick = 0;
    private readonly InGameTickManager _tickManager = new(); // 지연 실행 (페이즈 타이머 등). 방 액터 전용
    // ---- 게임 상태 (방 액터 전용) ----
    private readonly HashSet<uint> _alive = new();

    private void StartGame()
    {
        curTick = 0;
        _isPlaying = true;
        _alive.Clear();
        foreach (var member in _members)
            _alive.Add(member.Player.Id);

        // TODO: 직업 배정 (MafiaCount / PoliceCount / DoctorCount), 체력, 손패 분배, 퀘스트 배정
        // TODO: 첫 라운드 / 아침 페이즈 시작, 턴 순서

        Broadcast(new GameStartedNotification
        {
            roomId = Id,
            playerIds = _members.Select(m => m.Player.Id).ToArray(),
        });
        BroadcastState();
    }

    private void Eliminate(Player player, EliminateReason reason)
    {
        if (!_isPlaying || !_alive.Remove(player.Id))
            return;

        // TODO: 탈락자의 턴/손패/직업 처리
        Broadcast(new PlayerEliminatedNotification { playerId = player.Id, reason = reason });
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
        Broadcast(new GameEndedNotification { roomId = Id });

        _tickManager.Clear(); // 진행 중이던 페이즈 타이머 등 취소
        _isPlaying = false;
        _alive.Clear();
        foreach (var member in _members)
            member.IsReady = false;

        BroadcastState();
    }

    // 매 틱마다 호출되는 함수
    // 틱은 1초로 고정합니다.
    private void OnTick()
    {
        // TODO: 낮 밤 처리 시스템 구현하기
        curTick++;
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
