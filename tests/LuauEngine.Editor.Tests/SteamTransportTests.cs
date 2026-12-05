using LuauEngine.Networking;
using LuauEngine.Networking.Steam;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SteamTransportTests
{
    private static readonly int ProtocolVersion = TransformReplicationMessages.ProtocolVersion;

    [Fact]
    public void HostAndTwoClientsRunAReplicationSession()
    {
        using var session = new SteamTestSession(true, true);
        session.StartWithAvatars();
        var lobby = session.Lobby;

        Assert.Equal(SteamLobbyVisibility.FriendsOnly, lobby.Visibility);
        Assert.Equal(3, lobby.Members.Count);
        Assert.Equal("luau-engine", lobby.Data["engine"]);
        var protocolText = ProtocolVersion.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(protocolText, lobby.Data["protocol"]);
        Assert.Equal("steam-test", lobby.Data["scene"]);
        Assert.All(session.Members, member => Assert.Equal(2, member.SpawnedCount));
        var plan = session.Members[0].Replication.MigrationPlan!;
        Assert.Equal(
            session.Members.Select(member => NetworkEndpoint.Steam(member.User.LocalSteamId)),
            plan.Members.Select(member => member.Endpoint));

        session.ReplicationHost.SendSnapshot(session.HostWorld, 7);
        session.PumpUntil(() => session.Members.All(member => member.Replication.LatestTick == 7));

        var appliedButtons = new List<uint>();
        session.Members[0].Replication.SendInput(new Vector3(1.0, 0.0, 0.0), NetworkButtons.Jump);
        session.PumpUntil(() =>
        {
            session.ReplicationHost.ApplyQueuedInputs(
                session.HostWorld,
                (_, command) => appliedButtons.Add(command.Buttons));
            return appliedButtons.Count == 1;
        });
        Assert.Equal(NetworkButtons.Jump, appliedButtons.Single());

        var diff = new Dictionary<string, SharedStateValue> { ["coins"] = SharedStateValue.FromNumber(3) };
        session.ReplicationHost.SendSharedStateToAll(diff);
        session.PumpUntil(() => session.Members.All(member => member.SharedState?.ContainsKey("coins") == true));

        var firstPeerId = session.Members[0].Replication.LocalPeerId!.Value;
        Assert.Equal(20, session.Members[0].Client.RoundTripTimeMs);
        Assert.Equal(20, session.Host.GetRoundTripTimeMs(firstPeerId));
        Assert.Equal(1200 - 5, session.Host.GetMaxSequencedPayloadSize(firstPeerId));
    }

    [Fact]
    public void SequencedSendsDropStalePackets()
    {
        using var pair = new SteamTransportPair();
        pair.Connect();
        var clientReceived = new List<byte>();
        var hostReceived = new List<byte>();
        pair.Client.MessageReceived += payload => clientReceived.Add(payload[0]);
        pair.Host.MessageReceived += (_, payload) => hostReceived.Add(payload[0]);
        var peerId = pair.Host.PeerIds.Single();
        pair.Network.HoldUnreliable = true;

        foreach (var value in new byte[] { 201, 202, 203 })
        {
            pair.Host.SendSequenced(peerId, new[] { value });
            pair.Client.SendSequenced(new[] { value });
        }

        pair.Network.ReleaseHeldUnreliableInReverse();
        pair.PumpUntil(() => clientReceived.Count > 0 && hostReceived.Count > 0);
        pair.PumpFor(10);

        Assert.Equal(new byte[] { 203 }, clientReceived);
        Assert.Equal(new byte[] { 203 }, hostReceived);
    }

    [Fact]
    public void ConnectionsFromOutsideTheLobbyAreRejected()
    {
        using var pair = new SteamTransportPair();
        pair.StartHost();
        var outsider = pair.Network.AddUser("Outsider");
        var statuses = new List<SteamConnectionStatus>();
        outsider.ConnectionStatusChanged += statuses.Add;

        outsider.ConnectP2P(pair.HostUser.LocalSteamId);
        pair.PumpUntil(() =>
        {
            outsider.RunCallbacks();
            return statuses.Any(status => status.State == SteamConnectionState.ClosedByPeer);
        });

        var closed = statuses.Single(status => status.State == SteamConnectionState.ClosedByPeer);
        Assert.Equal(SteamEndReasons.Rejected, closed.EndReason);
        Assert.Empty(pair.Host.PeerIds);
        Assert.Equal(0, pair.Host.PendingConnectionCount);
    }

    [Fact]
    public void WrongProtocolIsRejectedByLobbyDataAndByTheHost()
    {
        using var pair = new SteamTransportPair();
        pair.StartHost();

        pair.Client.JoinLobby(pair.Host.LobbyId, ProtocolVersion + 1);
        pair.PumpUntil(() => pair.Client.LastDisconnectReason != null);
        Assert.Equal(NetworkDisconnectReason.ProtocolMismatch, pair.Client.LastDisconnectReason);
        Assert.Equal(0ul, pair.Client.LobbyId);
        Assert.Single(pair.Network.Lobbies[pair.Host.LobbyId].Members);

        // a lobby member that skips the lobby check still gets turned away by the host's hello check
        var rogue = pair.Network.AddUser("Rogue");
        var statuses = new List<SteamConnectionStatus>();
        rogue.ConnectionStatusChanged += statuses.Add;
        rogue.JoinLobby(pair.Host.LobbyId);
        var connection = rogue.ConnectP2P(pair.HostUser.LocalSteamId);
        pair.PumpUntil(() =>
        {
            rogue.RunCallbacks();
            return statuses.Any(status => status.State == SteamConnectionState.Connected);
        });
        var wrongHello = SteamFrames.WriteHello(ProtocolVersion + 1, Guid.NewGuid(), true);
        rogue.SendMessage(connection, wrongHello, reliable: true);
        pair.PumpUntil(() =>
        {
            rogue.RunCallbacks();
            return statuses.Any(status => status.State == SteamConnectionState.ClosedByPeer);
        });

        var closed = statuses.Single(status => status.State == SteamConnectionState.ClosedByPeer);
        Assert.Equal(SteamEndReasons.ProtocolMismatch, closed.EndReason);
        Assert.Empty(pair.Host.PeerIds);
    }

    [Fact]
    public void LobbiesWithoutTheEngineMarkerAreRejected()
    {
        using var pair = new SteamTransportPair();
        var stranger = pair.Network.AddUser("Stranger");
        stranger.CreateLobby(SteamLobbyVisibility.Public, 4);
        var strangerLobby = pair.Network.Lobbies.Keys.Single();

        pair.Client.JoinLobby(strangerLobby, ProtocolVersion);
        pair.PumpUntil(() => pair.Client.LastDisconnectReason != null);

        Assert.Equal(NetworkDisconnectReason.Rejected, pair.Client.LastDisconnectReason);
        Assert.Single(pair.Network.Lobbies[strangerLobby].Members);
    }

    [Fact]
    public void KickedClientSeesKickedAndTheHostReportsItOnTheNextPoll()
    {
        using var pair = new SteamTransportPair();
        pair.Connect();
        var peerId = pair.Host.PeerIds.Single();
        var disconnected = new List<(int PeerId, NetworkDisconnectReason Reason)>();
        pair.Host.PeerDisconnected += (id, reason) => disconnected.Add((id, reason));

        pair.Host.Kick(peerId);
        Assert.Empty(disconnected);
        pair.PumpUntil(() => pair.Client.LastDisconnectReason != null && disconnected.Count == 1);

        Assert.Equal(NetworkDisconnectReason.Kicked, pair.Client.LastDisconnectReason);
        Assert.Equal((peerId, NetworkDisconnectReason.LocalStop), disconnected.Single());
        Assert.Throws<InvalidOperationException>(() => pair.Host.Send(peerId, new byte[] { 1 }));
    }

    [Fact]
    public void LobbyCreationFailureIsReported()
    {
        using var pair = new SteamTransportPair();
        string? failure = null;
        pair.Host.LobbyFailed += reason => failure = reason;
        pair.HostUser.FailLobbyCreation = true;

        pair.Host.Start(ProtocolVersion);
        pair.PumpUntil(() => failure != null);

        Assert.Equal(0ul, pair.Host.LobbyId);
        Assert.Empty(pair.Network.Lobbies);
    }
}
