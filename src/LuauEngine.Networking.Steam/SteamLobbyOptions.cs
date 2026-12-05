namespace LuauEngine.Networking.Steam;

public sealed record SteamLobbyOptions(
    SteamLobbyVisibility Visibility = SteamLobbyVisibility.FriendsOnly,
    int MaxMembers = 8,
    string SceneName = "",
    int HandshakeTimeoutMs = 5000)
{
    // Steam caps lobbies at 250 members
    public const int MaxLobbyMembers = 250;

    public int MaxMembers { get; init; } = MaxMembers is >= 1 and <= MaxLobbyMembers
        ? MaxMembers
        : throw new ArgumentOutOfRangeException(nameof(MaxMembers));

    public string SceneName { get; init; } = SceneName ?? throw new ArgumentNullException(nameof(SceneName));

    public int HandshakeTimeoutMs { get; init; } = HandshakeTimeoutMs > 0
        ? HandshakeTimeoutMs
        : throw new ArgumentOutOfRangeException(nameof(HandshakeTimeoutMs));
}
