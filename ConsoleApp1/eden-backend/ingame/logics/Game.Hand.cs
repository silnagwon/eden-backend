using EdenBackend.Card;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Players;

namespace EdenBackend.InGame;

/// <summary>
/// 손패. 모두 방 액터에서 실행된다. 손패는 비공개라 변할 때마다 본인에게만 전체 목록을 보낸다.
///
///   라운드 시작 : 손패를 비우고 4장 지급
///   턴 시작     : 자기 아침 턴이 시작될 때 2장 드로우 (밤에는 드로우 없음. 기절자는 턴이 없으므로 못 받음)
///   상한        : 6장. 넘는 것은 허용하고, 자기 아침 턴이 끝날 때 초과분을 버린다.
///                 EndTurn 시 초과면 턴을 넘기지 않고 버리기를 요구(DiscardRequired)한다.
///                 버려서 6장 이하가 되면 턴이 넘어간다. 턴 시간이 다 되면 초과분을 무작위로 버린다.
///
/// 카드는 공용 덱 없이 매번 무작위로 생성한다. (CardManager.CreateCardByRandom)
/// </summary>
internal sealed partial class Game
{
    private const int StartingHandSize = 4;
    private const int DrawPerTurn = 2;
    private const int MaxHandSize = 6;

    // 현재 턴 플레이어가 EndTurn 했지만 손패가 초과라 버리기를 기다리는 중
    private bool _awaitingDiscard;

    /// <summary>라운드 시작 시 손패를 비우고 시작 장수만큼 지급한다.</summary>
    private void DealRoundHands()
    {
        foreach (var gp in _gamePlayers.Values)
        {
            gp.Cards.Clear();
            DrawCards(gp, StartingHandSize);
            SendHand(gp);
        }
    }

    /// <summary>자기 아침 턴 시작 시 드로우. NextTurn 이 턴을 줄 때 호출한다. (기절자는 턴을 건너뛰므로 받지 않음)</summary>
    private void DrawTurnCards(uint playerId)
    {
        if (!_gamePlayers.TryGetValue(playerId, out var gp))
            return;

        DrawCards(gp, DrawPerTurn);
        SendHand(gp);
    }

    private void DrawCards(InGamePlayer gp, int count)
    {
        for (int i = 0; i < count; i++)
            gp.Cards.Add(_cardManager.CreateCardByRandom());
    }

    private static int HandOverflow(InGamePlayer gp) => Math.Max(0, gp.Cards.Count - MaxHandSize);

    /// <summary>
    /// 지금 턴인 플레이어의 턴을 정리한다. NextTurn 에서 다음 사람에게 넘기기 전에 호출된다.
    /// 버리지 못한 초과분(시간 초과 등)은 무작위로 버리고, 버리기 대기도 끝낸다.
    /// </summary>
    private void DiscardOverflowRandomly()
    {
        _awaitingDiscard = false;

        if (CurrentTurnPlayerId is not { } id || !_gamePlayers.TryGetValue(id, out var gp))
            return;

        int overflow = HandOverflow(gp);
        if (overflow == 0)
            return;

        for (int i = 0; i < overflow; i++)
            gp.Cards.RemoveAt(Random.Shared.Next(gp.Cards.Count));
        SendHand(gp);
    }

    /// <summary>EndTurn 시 손패가 초과면 버리기를 요구하고 true 를 반환한다. (턴을 넘기지 않음)</summary>
    private bool RequireDiscardIfOverflow(InGamePlayer gp)
    {
        int overflow = HandOverflow(gp);
        if (overflow == 0)
            return false;

        _awaitingDiscard = true;
        gp.Send(new DiscardRequiredNotification { count = (uint)overflow });
        return true;
    }

    /// <summary>
    /// 초과분 버리기. 자기 아침 턴에만, 초과한 장수 이하로만 버릴 수 있다. (상한 아래로 버리는 것은 불가)
    /// 버리기 대기 중이었고 상한 이하가 되면 턴을 넘긴다.
    /// </summary>
    private void OnDiscardCard(Player player, DiscardCardRequest req)
    {
        if (CurrentTurnPlayerId != player.Id || !_gamePlayers.TryGetValue(player.Id, out var gp))
            return; // 자기 턴이 아님

        uint[] ids = req.cardInstanceIds;
        if (ids.Length == 0 || ids.Length > HandOverflow(gp) || ids.Distinct().Count() != ids.Length)
            return; // 버릴 수 없는 장수 / 중복

        if (!ids.All(id => gp.FindCard(id) != null))
            return; // 가지고 있지 않은 카드

        gp.Cards.RemoveAll(c => ids.Contains(c.InstanceId));
        SendHand(gp);

        if (_awaitingDiscard && HandOverflow(gp) == 0)
            NextTurn();
    }

    /// <summary>카드 효과로 손패가 바뀐 사람에게 각자의 손패를 보낸다.</summary>
    private static void SendChangedHands(CardContext context)
    {
        foreach (var gp in context.HandChanged)
            SendHand(gp);
    }

    private static void SendHand(InGamePlayer gp) => gp.Send(new HandUpdatedNotification { cards = MakeHand(gp) });

    /// <summary>패킷에 담을 손패 전체.</summary>
    private static HandCard[] MakeHand(InGamePlayer gp) =>
        gp.Cards.Select(c => new HandCard { cardInstanceId = c.InstanceId, cardId = c.CardId }).ToArray();
}
