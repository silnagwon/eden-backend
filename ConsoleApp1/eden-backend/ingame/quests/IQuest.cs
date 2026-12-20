using EdenBackend.Core.Dto;

namespace EdenBackend.InGame.Quests;

/// <summary>
/// 퀘스트. 라운드마다 플레이어에게 새로 부여된다. (InGamePlayer.QuestInsert)
///
///   Initiate : 진행할 플레이어를 받고, 판정에 필요한 이벤트를 구독한다.
///   진행     : 구독한 이벤트로 값(공격 횟수 등)을 갱신하고 완료를 검사한다.
///   완료     : IQuestContext.Complete 로 통보한다. (방이 QuestCompleted 로 처리)
///   Release  : 구독을 해제한다. 라운드 종료 / 게임 종료 / 퇴장 시 호출된다.
///
/// 모두 방 액터에서 실행된다.
/// </summary>
public interface IQuest
{
    QuestType Type { get; }
    int BonusScore { get; }

    /// <summary>진행하는 플레이어. Initiate 전에는 null.</summary>
    InGamePlayer? Owner { get; }

    bool IsCompleted { get; }

    /// <summary>대상이 있는 퀘스트의 대상 플레이어 Id. 없으면 0.</summary>
    uint TargetPlayerId { get; }

    /// <summary>이 플레이어(진영)에게 부여할 수 있는지. 배정 단계에서 진영에 맞지 않는 퀘스트를 거른다.</summary>
    bool IsAvailableFor(InGamePlayer player);

    void Initiate(InGamePlayer owner, IQuestContext context);

    void Release();
}

/// <summary>퀘스트가 쓰는 방 정보. 방 액터가 제공한다.</summary>
public interface IQuestContext
{
    /// <summary>현재 게임 참가자. (퇴장한 플레이어는 빠져 있음)</summary>
    IReadOnlyCollection<InGamePlayer> Players { get; }

    Random Random { get; }

    /// <summary>퀘스트 완료 통보. 방 액터 안에서 즉시 처리된다. (큐를 거치지 않음)</summary>
    void Complete(IQuest quest);
}
