using EdenBackend.Core.Dto;
using EdenBackend.Core.Sockets;
using EdenBackend.Core.Utils;
using EdenBackend.OutGame;
using EdenBackend.Players;

namespace EdenBackend.InGame;

/// <summary>
/// 방. 상태를 두 부분으로 나눠 각각 한 스레드만 만진다. (lock 없음)
///
///   설정 (Id, 이름, 인원, 직업 수, 비밀번호) : 생성 후 불변. 어디서든 읽어도 된다.
///   로비 상태 (멤버, 방장, 준비, IsPlaying)  : OutGame 스레드 전용. 이 파일.
///   게임 상태 (참가자, 생존자, 진행)         : 방 액터 전용. logics/Room.Game.cs
///
/// 두 부분은 이벤트로만 주고받는다.
///   OutGame → 방 : RoomEvent (StartGame, PlayerLeft)
///   방 → OutGame : OutGameEvent.GameEnded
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
    public int Id { get; }
    public string Name { get; }
    public int MaxPlayers { get; }
    public int MafiaCount { get; }
    public int PoliceCount { get; }
    public int DoctorCount { get; }
    public bool HasPassword => _password != null;

    // ---- 로비 상태 (OutGame 스레드 전용) ----
    private sealed class Member(Player player)
    {
        public Player Player { get; } = player;
        public bool IsReady { get; set; }
    }

    private readonly List<Member> _members = new(MaxPlayersLimit); // 입장 순서

    public Player Owner { get; private set; }
    public bool IsPlaying { get; internal set; }
    public int MemberCount => _members.Count;
    public bool IsFull => _members.Count >= MaxPlayers;

    internal Room(int id, string name, int maxPlayers, int mafiaCount, int policeCount, int doctorCount,
        string? password, Player owner, OutGameWorld outGame)
    {
        Id = id;
        Name = name;
        MaxPlayers = maxPlayers;
        MafiaCount = mafiaCount;
        PoliceCount = policeCount;
        DoctorCount = doctorCount;
        _password = password;
        _outGame = outGame;

        Owner = owner;
        _members.Add(new Member(owner));
    }

    public static bool ValidateSettings(int maxPlayers, int mafia, int police, int doctor) =>
        maxPlayers is >= MinPlayers and <= MaxPlayersLimit
        && mafia >= 1 && police >= 0 && doctor >= 0
        && mafia + police + doctor <= maxPlayers;

    /// <summary>null / 빈 문자열은 비밀번호 없음.</summary>
    public static string? NormalizePassword(string? password) =>
        string.IsNullOrEmpty(password) ? null : password;

    public bool CheckPassword(string? password) =>
        _password == null || string.Equals(_password, NormalizePassword(password), StringComparison.Ordinal);

    // ------------------------------------------------------------------
    // 로비 상태 조작 (OutGame 스레드 전용)
    // ------------------------------------------------------------------

    internal void AddMember(Player player) => _members.Add(new Member(player));

    /// <summary>멤버 제거. 방장이었다면 가장 먼저 들어온 사람에게 위임한다.</summary>
    internal bool RemoveMember(Player player)
    {
        int index = _members.FindIndex(m => m.Player == player);
        if (index < 0)
            return false;

        _members.RemoveAt(index);
        if (Owner == player && _members.Count > 0)
        {
            Owner = _members[0].Player;
            _members[0].IsReady = false; // 방장은 준비 대상이 아님
        }
        return true;
    }

    internal Player[] RemoveAllMembers()
    {
        var players = SnapshotPlayers();
        _members.Clear();
        return players;
    }

    internal Player? FindMember(int playerId) => _members.Find(m => m.Player.Id == playerId)?.Player;

    internal void SetReady(Player player, bool isReady)
    {
        var member = _members.Find(m => m.Player == player);
        if (member != null)
            member.IsReady = isReady;
    }

    internal void ResetReady()
    {
        foreach (var member in _members)
            member.IsReady = false;
    }

    /// <summary>시작 조건: 인원 >= 6, 직업 수 <= 인원, 방장 제외 전원 준비.</summary>
    internal Result CanStart()
    {
        if (_members.Count < MinPlayers) return Result.NotEnoughPlayers;
        if (MafiaCount + PoliceCount + DoctorCount > _members.Count) return Result.NotEnoughPlayers;
        if (_members.Exists(m => m.Player != Owner && !m.IsReady)) return Result.NotAllReady;
        return Result.Ok;
    }

    internal Player[] SnapshotPlayers() => _members.Select(m => m.Player).ToArray();

    internal void Broadcast(IPacket packet)
    {
        foreach (var member in _members)
            member.Player.Send(packet);
    }

    internal void BroadcastState() => Broadcast(ToStateNotify());

    internal RoomSummary ToSummary() => new()
    {
        RoomId = Id,
        RoomName = Name,
        OwnerNickname = Owner.Nickname ?? "",
        MemberCount = _members.Count,
        MaxPlayers = MaxPlayers,
        HasPassword = HasPassword,
        IsPlaying = IsPlaying,
    };

    internal RoomStateNotify ToStateNotify() => new()
    {
        RoomId = Id,
        RoomName = Name,
        OwnerId = Owner.Id,
        MaxPlayers = MaxPlayers,
        MafiaCount = MafiaCount,
        PoliceCount = PoliceCount,
        DoctorCount = DoctorCount,
        HasPassword = HasPassword,
        IsPlaying = IsPlaying,
        Members = _members.Select(m => new RoomMemberInfo
        {
            PlayerId = m.Player.Id,
            Nickname = m.Player.Nickname ?? "",
            IsReady = m.IsReady,
        }).ToArray(),
    };
}
