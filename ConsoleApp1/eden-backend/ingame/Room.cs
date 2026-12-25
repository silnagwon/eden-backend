using EdenBackend.Card;
using EdenBackend.Core.Dto;
using EdenBackend.Core.Dto.Notification;
using EdenBackend.Core.Dto.Request;
using EdenBackend.Core.Dto.Response;
using EdenBackend.Core.Sockets;
using EdenBackend.Core.Utils;
using EdenBackend.OutGame;
using EdenBackend.Players;

namespace EdenBackend.InGame;

/// <summary>
/// 방. 멤버와 대기실을 맡고, 게임 진행은 게임마다 새로 만드는 <see cref="Game" /> 에 맡긴다. 모두 방 액터에서 실행된다. (lock 없음)
///
///   설정 (Id, 이름, 인원, 직업 수, 비밀번호) : 생성 후 불변. 어디서든 읽어도 된다.
///   그 외 전부 (멤버, 방장, 준비, 게임)        : 방 액터 전용.
///     대기실 처리 : logics/Room.Lobby.cs
///     게임 진행   : Game.cs, logics/Game.*.cs
///
/// OutGame 과는 이벤트로만 주고받는다.
///   OutGame → 방 : RoomEvent (Created, Join, Leave, ProfileChanged, PlayerPacket)
///   방 → OutGame : OutGameEvent (JoinRejected, MemberRemoved, RoomSummaryChanged, RoomClosed)
/// </summary>
public sealed partial class Room : Actor<RoomEvent>
{
    public const int MinPlayers = 6;
    public const int MaxPlayersLimit = 12;
    public const int NameMaxLength = 20;
    public const int PasswordMaxLength = 32;

    private readonly OutGameWorld _outGame;
    private readonly string? _password;

    // ---- 설정 (불변) ----
    public uint Id { get; }
    public string Name { get; }
    public int MaxPlayers { get; }
    public int MafiaCount { get; }
    public int PoliceCount { get; }
    public int DoctorCount { get; }
    public bool HasPassword => _password != null;

    // ---- 방 액터 전용 ----
    private sealed class Member(Player player, uint joinId, MemberProfile profile)
    {
        public Player Player { get; } = player;
        public uint JoinId { get; } = joinId; // 이 멤버로 들어온 참가의 번호 (Player.JoinId 사본)
        public MemberProfile Profile { get; set; } = profile;
        public bool IsReady { get; set; }
    }

    private readonly List<Member> _members = new(MaxPlayersLimit); // 입장 순서
    private Player _owner;
    private Game? _game; // 진행 중인 게임. 대기 중이면 null
    private readonly CardManager _cardManager = new(); // 방에서 게임을 여러 번 해도 카드 InstanceId 가 겹치지 않도록 방이 들고 있는다

    private bool IsPlaying => _game != null;

    public bool Closed
    {
        get => _closed;
        private set
        {
            _closed = value;
        }
    }
    private volatile bool _closed; // RoomTimer 스레드에서도 읽는다. 제거되었거나 비어서 닫힘. 이후 참가는 RoomNotFound

    /// <summary>
    /// OutGame 스레드에서 생성된다. 생성자에서 쓴 값은 첫 Post 이후 액터에서 보인다. (큐가 happens-before 보장)
    /// </summary>
    internal Room(uint id, string name, uint maxPlayers, SpecialRole specialRole, string? password,
        Player owner, uint ownerJoinId, MemberProfile ownerProfile, OutGameWorld outGame)
    {
        Id = id;
        Name = name;
        // DTO 참조를 들고 있지 않고 값을 복사해 불변으로 둔다. (범위는 ValidateSettings 에서 확인됨)
        MaxPlayers = (int)maxPlayers;
        MafiaCount = (int)specialRole.mafiaCount;
        PoliceCount = (int)specialRole.policeCount;
        DoctorCount = (int)specialRole.doctorCount;
        _password = password;
        _outGame = outGame;

        _owner = owner;
        _members.Add(new Member(owner, ownerJoinId, ownerProfile));
    }

    /// <summary>
    /// CreateRoomRequest.Validate 가 이미 확인한 것(specialRole null, maxPlayers > 12, 직업 합 > maxPlayers) 외의 규칙.
    /// </summary>
    public static bool ValidateSettings(uint maxPlayers, SpecialRole role) =>
        maxPlayers >= MinPlayers && role.mafiaCount >= 1;

    /// <summary>null / 빈 문자열은 비밀번호 없음.</summary>
    public static string? NormalizePassword(string? password) =>
        string.IsNullOrEmpty(password) ? null : password;

    private bool CheckPassword(string? password) =>
        _password == null || string.Equals(_password, NormalizePassword(password), StringComparison.Ordinal);

    protected override void OnEvent(RoomEvent ev)
    {
        switch (ev)
        {
            case RoomEvent.Created:
                OnCreated();
                break;

            case RoomEvent.Join e:
                OnJoin(e.Player, e.JoinId, e.Profile, e.Password);
                break;

            case RoomEvent.Leave e:
                OnLeave(e.Player, e.Reason, e.Respond);
                break;

            case RoomEvent.ProfileChanged e:
                OnProfileChanged(e.Player, e.Profile);
                break;

            case RoomEvent.PlayerPacket e:
                OnPlayerPacket(e.Player, e.Packet);
                break;
            case RoomEvent.Tick:
                _game?.Tick();
                break;
        }
    }

    // ------------------------------------------------------------------
    // 공용 (방 액터 전용)
    // ------------------------------------------------------------------

    private Member? FindMember(Player player) => _members.Find(m => m.Player == player);

    private Member? FindMember(uint playerId) => _members.Find(m => m.Player.Id == playerId);

    internal void Broadcast(IPacket packet)
    {
        foreach (var member in _members)
            member.Player.Send(packet);
    }

    /// <summary>
    /// OutGame 의 방 목록 요약을 갱신하고, 방 상태를 멤버 전체에 보낸다.
    /// 요약을 먼저 넣어서, 클라가 새 상태를 받은 시점에는 OutGame 쪽 요약도 이미 큐에 들어가 있게 한다.
    /// </summary>
    private void BroadcastState()
    {
        _outGame.Post(new OutGameEvent.RoomSummaryChanged(this, ToSummary()));
        Broadcast(ToStateNotification());
    }

    /// <summary>방을 닫는다. 남은 멤버는 OutGame 이 방 소속을 해제한다.</summary>
    private void Close()
    {
        Closed = true;
        _game = null;
        var players = _members.Select(m => m.Player).ToArray();
        _members.Clear();
        _outGame.Post(new OutGameEvent.RoomClosed(this, players));
    }

    /// <summary>OutGame 이 생성 직후(첫 Post 전)에도 호출한다.</summary>
    internal RoomSummary ToSummary() => new()
    {
        roomId = Id,
        roomName = Name,
        ownerNickname = FindMember(_owner)?.Profile.Nickname ?? "",
        memberCount = (uint)_members.Count,
        maxPlayers = (uint)MaxPlayers,
        hasPassword = HasPassword,
        isPlaying = IsPlaying,
    };

    private RoomStateNotification ToStateNotification() => new()
    {
        roomId = Id,
        roomName = Name,
        ownerId = _owner.Id,
        maxPlayers = (uint)MaxPlayers,
        specialRole = new SpecialRole
        {
            mafiaCount = (uint)MafiaCount,
            policeCount = (uint)PoliceCount,
            doctorCount = (uint)DoctorCount,
        },
        hasPassword = HasPassword,
        isPlaying = IsPlaying,
        members = _members.Select(m => new RoomMemberInfo
        {
            playerId = m.Player.Id,
            nickname = m.Profile.Nickname,
            colorId = m.Profile.ColorId,
            faceId = m.Profile.FaceId,
            hatId = m.Profile.HatId,
            isReady = m.IsReady,
        }).ToArray(),
    };

    /// <summary>방 관련 요청에 대한 실패 응답. 응답이 없는 요청이면 null. (OutGame 도 사용)</summary>
    internal static IPacket? MakeFailure(IPacket request, Result result) => request switch
    {
        ReadyRequest => new ReadyResponse { result = result },
        StartGameRequest => new StartGameResponse { result = result },
        KickRequest => new KickResponse { result = result },
        RemoveRoomRequest => new RemoveRoomResponse { result = result },
        SynchronizeStateRequest => new SynchronizeStateResponse { result = result, game = null },
        _ => null,
    };
}
