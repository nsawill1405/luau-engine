using LuauEngine.Networking;
using LuauEngine.Networking.Steam;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SteamMigrationTests
{
    private static readonly TimeSpan MigrationTimeout = TimeSpan.FromSeconds(8);

    [Fact]
    public void LeavingHostGivesTheLobbyToThePlanSuccessor()
    {
        using var session = new SteamTestSession(true, true);
        session.StartWithAvatars();
        var successor = session.Members[0];
        var member = session.Members[1];
        var lobbyId = session.Host.LobbyId;
        var memberNetworkId = member.Replication.OwnedNetworkId!.Value;

        session.ReplicationHost.LeaveWithMigration();
        session.IsHostLive = false;
        session.PumpUntil(() => session.Members.All(entry => entry.CompletedAs != null), MigrationTimeout);
        var newHost = (SteamLobbyHost)successor.Migrator.Host!;
        session.PumpUntil(() => member.Replication.OwnedNetworkId == memberNetworkId);

        Assert.Equal(true, successor.CompletedAs);
        Assert.Equal(false, member.CompletedAs);
        Assert.Equal(NetworkDisconnectReason.HostShutdown, member.FirstDisconnectReason);
        Assert.Contains((lobbyId, successor.User.LocalSteamId), session.HostUser.OwnerChanges);
        Assert.Equal(successor.User.LocalSteamId, session.Network.Lobbies[lobbyId].OwnerSteamId);
        Assert.DoesNotContain(session.HostUser.LocalSteamId, session.Network.Lobbies[lobbyId].Members);
        Assert.Equal(lobbyId, newHost.LobbyId);
        Assert.Equal(member.Client.MemberToken, newHost.GetMember(newHost.PeerIds.Single())!.MemberToken);

        successor.Migrator.ReplicationHost!.SendSnapshot(successor.World, 99);
        session.PumpUntil(() => member.Replication.LatestTick == 99);
    }

    [Fact]
    public void TimedOutHostIsReplacedInPlanOrderEvenWhenSteamPicksAnotherOwner()
    {
        using var session = new SteamTestSession(true, true);
        session.StartWithAvatars();
        var successor = session.Members[0];
        var member = session.Members[1];
        var lobbyId = session.Host.LobbyId;

        // Steam hands the lobby to the second member, but the plan says the first one hosts next
        session.Network.Crash(session.HostUser, member.User.LocalSteamId);
        session.IsHostLive = false;
        session.Network.Lobbies[lobbyId].Data.Clear();
        session.PumpUntil(() => session.Members.All(entry => entry.CompletedAs != null), MigrationTimeout);
        session.PumpUntil(() => session.Network.Lobbies[lobbyId].Data.ContainsKey("engine"));

        Assert.All(session.Members, entry =>
            Assert.Equal(NetworkDisconnectReason.Timeout, entry.FirstDisconnectReason));
        Assert.Equal(true, successor.CompletedAs);
        Assert.Equal(false, member.CompletedAs);
        Assert.Contains((lobbyId, successor.User.LocalSteamId), member.User.OwnerChanges);
        Assert.Equal(successor.User.LocalSteamId, session.Network.Lobbies[lobbyId].OwnerSteamId);
        Assert.Equal("steam-test", session.Network.Lobbies[lobbyId].Data["scene"]);
        Assert.Single(successor.Migrator.Host!.PeerIds);
    }

    [Fact]
    public void StoppingTheMigratedHostClientKeepsItsLobbySeat()
    {
        using var session = new SteamTestSession(true, false);
        session.StartWithAvatars();
        var successor = session.Members[0];
        var lobbyId = session.Host.LobbyId;

        session.ReplicationHost.LeaveWithMigration();
        session.IsHostLive = false;
        session.PumpUntil(() => session.Members.All(entry => entry.CompletedAs != null), MigrationTimeout);
        successor.Client.Stop();

        Assert.Contains(successor.User.LocalSteamId, session.Network.Lobbies[lobbyId].Members);
        session.PumpUntil(() => session.Members[1].Replication.MigrationPlan?.Members.Count == 1);
        Assert.Empty(session.Members[1].Replication.MigrationPlan!.Successors);
    }
}
