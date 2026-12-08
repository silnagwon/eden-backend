using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

/// <summary>
/// <i>Outgame</i>
/// 닉네임을 설정하는 요청. 방 생성/참가 전에 필요하다.
/// </summary>
[MemoryPackable]
public partial class SetNicknameRequest : IPacket
{
    public required string nickname;

    [MemoryPackOnDeserialized]
    private void Validate()
    {
        if (string.IsNullOrWhiteSpace(nickname))
        {
            throw new InvalidDataException("The nickname cannot be null or empty.");
        }
    }
}
