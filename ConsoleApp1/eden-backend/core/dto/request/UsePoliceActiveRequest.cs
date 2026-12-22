using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

/// <summary>
/// <i>Ingame</i>
/// 경찰 능력 사용에 대한 요청. 밤에 카드 제출 대신 쓴다. (조사한 밤에는 카드를 낼 수 없다)
/// 손패 1장을 효과 없이 버리고 1명을 조사한다. 성공하면 PoliceResultNotification 이 온다.
/// </summary>
[MemoryPackable]
public partial class UsePoliceActiveRequest : IPacket
{
    public required uint discardCardInstanceId; // 이름 보류
    public required uint targetPlayerId;

    // [MemoryPackOnDeserialized]
    // private void Validate() {}
}