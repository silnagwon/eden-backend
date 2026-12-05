using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Request;

/// <summary>
/// <i>Ingame</i>
/// 채팅 내용에 대한 요청.
/// </summary>
[MemoryPackable]
public partial class ChatRequest : IPacket
{
    public required string message;

    [MemoryPackOnDeserialized]
    private void Validate()
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new InvalidDataException("The message cannot be null or empty.");
        }
    }
}