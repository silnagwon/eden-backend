using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Response;

/// <summary>
/// <i>Outgame</i>
/// 닉네임 설정 결과. 내 플레이어 id 를 함께 돌려준다.
/// </summary>
[MemoryPackable]
public partial class SetNicknameResponse : IPacket
{
    public required Result result;
    public required uint playerId;
}
