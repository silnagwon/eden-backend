using EdenBackend.Core.Dto.Request;
using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto.Notification;

/// <summary>
/// <i>Outgame</i>
/// 방 상태가 바뀔 때마다(입장, 퇴장, 준비, 커스터마이징, 방장 변경, 시작/종료) 방 전체에 보낸다.
/// </summary>
[MemoryPackable]
public partial class RoomStateNotification : IPacket
{
    public required uint roomId;
    public required string roomName;
    public required uint ownerId;
    public required uint maxPlayers;
    public required SpecialRole specialRole;
    public required bool hasPassword;
    public required bool isPlaying;
    public required RoomMemberInfo[] members; // 입장 순서
}

[MemoryPackable]
public partial class RoomMemberInfo
{
    public required uint playerId;
    public required string nickname;
    public required uint colorId; // 목도리 색. 0 이면 미설정
    public required uint faceId;  // 0 이면 미설정
    public required bool isReady;
    public required uint hatId;   // 0 이면 모자 없음
}
