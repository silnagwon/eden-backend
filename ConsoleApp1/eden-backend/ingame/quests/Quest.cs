using EdenBackend.Core.Dto;

namespace EdenBackend.InGame.Quests;

/// <summary>
/// 퀘스트 공통 처리. 완료는 한 번만, 해제 후에는 완료되지 않는다.
/// 하위 클래스는 OnInitiate 에서 구독하고 OnRelease 에서 같은 대상을 해제한다.
/// </summary>
public abstract class Quest : IQuest
{
    private IQuestContext? _context;
    private bool _released;

    public abstract QuestType Type { get; }
    public abstract int BonusScore { get; }
    public InGamePlayer? Owner { get; private set; }
    public bool IsCompleted { get; private set; }
    public virtual uint TargetPlayerId => 0;

    public virtual bool IsAvailableFor(InGamePlayer player) => true;

    public void Initiate(InGamePlayer owner, IQuestContext context)
    {
        if (Owner != null)
            throw new InvalidOperationException($"{GetType().Name} already initiated");

        Owner = owner;
        _context = context;
        OnInitiate(owner, context);
    }

    public void Release()
    {
        if (_released || Owner == null)
            return;

        _released = true;
        OnRelease(Owner);
    }

    /// <summary>완료 처리. 이미 완료했거나 해제된 퀘스트면 무시한다.</summary>
    protected void Complete()
    {
        if (IsCompleted || _released || _context == null)
            return;

        IsCompleted = true;
        _context.Complete(this);
    }

    protected abstract void OnInitiate(InGamePlayer owner, IQuestContext context);
    protected abstract void OnRelease(InGamePlayer owner);
}
