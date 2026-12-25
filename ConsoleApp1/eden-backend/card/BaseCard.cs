namespace EdenBackend.Card;

/// <summary>
/// 모든 카드의 공통 구현. 카드는 자신의 규칙(대상, 밤 처리 순서, 방어 가능 여부)과 효과(Apply)를 직접 가진다.
/// 게임 진행(Game)은 카드 종류를 구분하지 않고, 이 규칙에 따라 검사하고 순서대로 Apply 를 부른다.
///
/// 카드 추가 방법
///   1. CardId 에 값을 추가한다. (백의 자리가 종류. 새 종류면 CardType 과 GetCardType 에도 추가)
///   2. items 에 이 클래스를 상속한 카드를 만든다. 효과는 <see cref="CardContext" /> 의 동작을 조합한다.
///   3. CardManager.RegisterCards 에 등록한다.
/// </summary>
public abstract class BaseCard
{
    public CardId CardId { get; private set; }
    public CardType CardType { get; private set; } // ID를 통해 직접 구할 필요 없이 가져올 수 있도록 제공하는 property입니다
    public uint InstanceId { get; internal set; } // 방 안에서 카드 한 장을 가리키는 ID. CardManager 가 생성 시 부여합니다

    protected BaseCard(CardId cardId)
    {
        CardId = cardId;
        CardType = cardId.GetCardType();
    }

    /// <summary>누구에게 쓸 수 있는지.</summary>
    public abstract CardTarget TargetRule { get; }

    /// <summary>밤에 처리되는 단계. 같은 단계끼리는 제출한 순서로 처리한다.</summary>
    public abstract NightStep NightStep { get; }

    /// <summary>
    /// 방어할 수 있는 공격인지. 막히면 카드 전체가 효과를 내지 않는다. 대상이 있는 카드여야 한다. true 면
    ///   아침 : 대상의 방어 반응을 기다린 뒤 적용한다. 한 번에 하나만 기다릴 수 있어 한 턴에 1장만 쓸 수 있다.
    ///   밤   : 마피아가 낸 것을 먼저 처리한다. (방어가 마피아의 공격부터 막도록)
    /// </summary>
    public virtual bool CanBeBlocked => false;

    /// <summary>공격을 막는 카드인지. true 면 아침에는 자기 턴에 쓸 수 없고, 공격받을 때 반응으로만 낼 수 있다.</summary>
    public virtual bool BlocksAttack => false;

    /// <summary>효과를 적용한다. 대상은 이미 검사되어 있다. 공격이 막히면 불리지 않는다.</summary>
    public abstract void Apply(CardContext context);
}
