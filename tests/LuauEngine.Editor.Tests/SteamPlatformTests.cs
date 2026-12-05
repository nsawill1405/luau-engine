using LuauEngine.Networking;
using LuauEngine.Networking.Steam;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SteamPlatformTests
{
    [Fact]
    public void UnavailablePlatformCarriesItsReasonAndRefusesTransports()
    {
        using var platform = SteamPlatform.Unavailable(SteamSettings.SpacewarAppId, "Steam is not running.");
        using var host = new SteamLobbyHost(platform, new SteamLobbyOptions());
        using var client = new SteamLobbyClient(platform, new NetworkSettings(), canBecomeHost: true);

        platform.Poll();
        Assert.False(platform.IsAvailable);
        Assert.Equal("Steam is not running.", platform.FailureReason);
        Assert.Throws<InvalidOperationException>(() => host.Start(TransformReplicationMessages.ProtocolVersion));
        var protocolVersion = TransformReplicationMessages.ProtocolVersion;
        Assert.Throws<InvalidOperationException>(() => client.JoinLobby(42, protocolVersion));
        Assert.Throws<InvalidOperationException>(() => platform.OpenInviteOverlay(42));
        Assert.False(host.IsRunning);
    }

    [Fact]
    public void InvitesReachThePlatformAndTheOverlayOpensForTheLobby()
    {
        var network = new FakeSteamNetwork();
        using var platform = network.CreatePlatform("Player");
        var user = FakeSteamNetwork.UserOf(platform);
        var requested = new List<ulong>();
        platform.LobbyJoinRequested += requested.Add;

        user.SimulateJoinRequest(1234);
        Assert.Empty(requested);
        platform.Poll();
        platform.OpenInviteOverlay(1234);

        Assert.Equal(new ulong[] { 1234 }, requested);
        Assert.Equal(new ulong[] { 1234 }, user.InviteOverlayLobbies);
        Assert.Equal("Player", platform.PersonaName);
        platform.Dispose();
        Assert.True(user.IsDisposed);
        Assert.False(platform.IsAvailable);
    }

    [Fact]
    public void LaunchArgumentsAndAppIdsParseStrictly()
    {
        var launchArguments = new[] { "-x", "+connect_lobby", "109775240000000001" };
        Assert.True(SteamLaunchArguments.TryGetConnectLobby(launchArguments, out var lobbyId));
        Assert.Equal(109775240000000001ul, lobbyId);
        Assert.False(SteamLaunchArguments.TryGetConnectLobby(new[] { "+connect_lobby" }, out _));
        Assert.False(SteamLaunchArguments.TryGetConnectLobby(new[] { "+connect_lobby", "abc" }, out _));
        Assert.False(SteamLaunchArguments.TryParseLobbyId("0", out _));
        Assert.True(SteamLaunchArguments.TryParseLobbyId(" 77 ", out var trimmed));
        Assert.Equal(77ul, trimmed);

        Assert.Equal(480u, SteamSettings.Parse(null).AppId);
        Assert.Equal(480u, SteamSettings.Parse(" ").AppId);
        Assert.Equal(1234u, SteamSettings.Parse("1234").AppId);
        Assert.Throws<FormatException>(() => SteamSettings.Parse("-5"));
        Assert.Throws<FormatException>(() => SteamSettings.Parse("0"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SteamLobbyOptions(MaxMembers: 0));
    }
}
