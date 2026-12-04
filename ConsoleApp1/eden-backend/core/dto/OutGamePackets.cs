using EdenBackend.Core.Sockets;
using MemoryPack;

namespace EdenBackend.Core.Dto;

// =====================================================================
// OutGame 패킷 (target = OutGame)
// =====================================================================

// ---- 초기화 완료: 접속 후 클라이언트 준비가 끝났다는 신호. 이전에는 다른 요청을 받지 않는다.
[MemoryPackable] public partial class InitCompleteReq : IPacket { }
[MemoryPackable] public partial class InitCompleteRes : IPacket
{
    public Result Result { get; set; }
    public int PlayerId { get; set; }
}

// ---- 닉네임 설정 (방 생성/입장 전에 필요)
[MemoryPackable] public partial class SetNicknameReq : IPacket
{
    public string Nickname { get; set; } = "";
}
[MemoryPackable] public partial class SetNicknameRes : IPacket
{
    public Result Result { get; set; }
}

// ---- 방 조회
[MemoryPackable] public partial class RoomListReq : IPacket
{
    /// <summary>페이지 시작 위치. 한 번에 최대 RoomListRes.PageSize 개를 돌려준다.</summary>
    public int Offset { get; set; }
}
[MemoryPackable] public partial class RoomListRes : IPacket
{
    public const int PageSize = 50;
    public Result Result { get; set; }
    public int TotalCount { get; set; }
    public RoomSummary[] Rooms { get; set; } = [];
}
[MemoryPackable] public partial class RoomSummary
{
    public int RoomId { get; set; }
    public string RoomName { get; set; } = "";
    public string OwnerNickname { get; set; } = "";
    public int MemberCount { get; set; }
    public int MaxPlayers { get; set; }
    public bool HasPassword { get; set; }
    public bool IsPlaying { get; set; }
}

// ---- 방 생성
[MemoryPackable] public partial class CreateRoomReq : IPacket
{
    public string RoomName { get; set; } = "";
    public int MaxPlayers { get; set; }
    public int MafiaCount { get; set; }
    public int PoliceCount { get; set; }
    public int DoctorCount { get; set; }
    /// <summary>null 또는 빈 문자열이면 공개방.</summary>
    public string? Password { get; set; }
}
[MemoryPackable] public partial class CreateRoomRes : IPacket
{
    public Result Result { get; set; }
    public int RoomId { get; set; }
}

// ---- 방 입장
[MemoryPackable] public partial class JoinRoomReq : IPacket
{
    public int RoomId { get; set; }
    public string? Password { get; set; }
}
[MemoryPackable] public partial class JoinRoomRes : IPacket
{
    public Result Result { get; set; }
    public int RoomId { get; set; }
}

// ---- 방 퇴장
[MemoryPackable] public partial class LeaveRoomReq : IPacket
{
    public int RoomId { get; set; }
}
[MemoryPackable] public partial class LeaveRoomRes : IPacket
{
    public Result Result { get; set; }
}

// ---- 방 삭제 (방장, 대기 상태에서만)
[MemoryPackable] public partial class DeleteRoomReq : IPacket
{
    public int RoomId { get; set; }
}
[MemoryPackable] public partial class DeleteRoomRes : IPacket
{
    public Result Result { get; set; }
}

// ---- 준비 (방장 제외)
[MemoryPackable] public partial class ReadyReq : IPacket
{
    public bool IsReady { get; set; }
}
[MemoryPackable] public partial class ReadyRes : IPacket
{
    public Result Result { get; set; }
}

// ---- 게임 시작 (방장, 인원 >= 6, 방장 제외 전원 준비)
[MemoryPackable] public partial class StartGameReq : IPacket
{
    public int RoomId { get; set; }
}
[MemoryPackable] public partial class StartGameRes : IPacket
{
    public Result Result { get; set; }
}

// ---- 강퇴 (방장, 대기 상태에서만)
[MemoryPackable] public partial class KickReq : IPacket
{
    public int TargetPlayerId { get; set; }
}
[MemoryPackable] public partial class KickRes : IPacket
{
    public Result Result { get; set; }
}

// ---- 채팅 (방 안에서만. 대기/게임 중 모두 OutGame 이 방 멤버에게 전달)
[MemoryPackable] public partial class ChatReq : IPacket
{
    public string Message { get; set; } = "";
}
[MemoryPackable] public partial class ChatNotify : IPacket
{
    public int PlayerId { get; set; }
    public string Nickname { get; set; } = "";
    public string Message { get; set; } = "";
}

// ---- 서버 → 클라 알림
/// <summary>방 상태가 바뀔 때마다(입장, 퇴장, 준비, 방장 변경, 시작/종료) 방 전체에 보낸다.</summary>
[MemoryPackable] public partial class RoomStateNotify : IPacket
{
    public int RoomId { get; set; }
    public string RoomName { get; set; } = "";
    public int OwnerId { get; set; }
    public int MaxPlayers { get; set; }
    public int MafiaCount { get; set; }
    public int PoliceCount { get; set; }
    public int DoctorCount { get; set; }
    public bool HasPassword { get; set; }
    public bool IsPlaying { get; set; }
    /// <summary>입장 순서.</summary>
    public RoomMemberInfo[] Members { get; set; } = [];
}
[MemoryPackable] public partial class RoomMemberInfo
{
    public int PlayerId { get; set; }
    public string Nickname { get; set; } = "";
    public bool IsReady { get; set; }
}

[MemoryPackable] public partial class KickedNotify : IPacket
{
    public int RoomId { get; set; }
}

[MemoryPackable] public partial class RoomDeletedNotify : IPacket
{
    public int RoomId { get; set; }
}
