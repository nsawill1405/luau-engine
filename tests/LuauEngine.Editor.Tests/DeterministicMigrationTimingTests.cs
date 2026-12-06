using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

// migration timing driven by a hand-wound clock: no udp, no sleeps, every assertion exact
public sealed class DeterministicMigrationTimingTests
{
    private static readonly NetworkSettings Settings = new(
        DisconnectTimeoutMs: 1000,
        PingIntervalMs: 200,
        ReconnectDelayMs: 100,
        MigrationCandidateTimeoutMs: 500);

    [Fact]
    public void CandidateSlotsAdvanceOnlyWhenTheClockDoes()
    {
        ManualTimeProvider clock = new();
        StubClientTransport client = new();
        var registry = new NetworkSpawnRegistry();
        EcsWorld world = SceneWorldFactory.CreateWorld(new SceneDocument());
        var replicationClient = new TransformReplicationClient(client, registry);
        replicationClient.AttachWorld(world);
        StubMigrationTransportFactory factory = new();
        using var migrator = new HostMigrator(
            replicationClient, world, registry, new SnapshotSettings(), factory, clock);

        Guid selfToken = client.MemberToken;
        var firstEndpoint = NetworkEndpoint.Direct("127.0.0.1", 40001);
        var ownEndpoint = NetworkEndpoint.Direct("127.0.0.1", 40002);
        var plan = new MigrationPlan(Guid.NewGuid(), 1, 1, new[]
        {
            new MigrationMember(Guid.NewGuid(), 1, firstEndpoint),
            new MigrationMember(selfToken, 2, ownEndpoint)
        });
        client.RaiseMessage(MigrationMessages.WriteMigrationPlan(plan));
        var manifest = new NetworkEntityManifest(
            Array.Empty<NetworkEntityBinding>(),
            Array.Empty<NetworkSpawnEntry>(),
            Array.Empty<SceneObjectId>());
        client.RaiseMessage(EntityManifestMessages.WriteEntityManifest(manifest));
        client.RaiseDisconnected(NetworkDisconnectReason.Timeout);

        // the first poll starts the migration against the first successor in slot zero
        migrator.Poll();
        Assert.Equal(HostMigrationPhase.Migrating, migrator.Phase);
        Assert.Equal(1, factory.ReconnectAttempts);

        // winding less than one slot keeps retrying the same candidate, never the next
        clock.Advance(TimeSpan.FromMilliseconds(Settings.MigrationCandidateTimeoutMs - 100));
        migrator.Poll();
        Assert.Equal(HostMigrationPhase.Migrating, migrator.Phase);
        Assert.Equal(0, factory.CancelAttempts);
        Assert.Null(migrator.ReplicationHost);

        // winding past the first slot abandons it; the next candidate is this member, so it hosts
        clock.Advance(TimeSpan.FromMilliseconds(200));
        migrator.Poll();
        Assert.True(migrator.Phase == HostMigrationPhase.Host,
            "phase " + migrator.Phase + " reconnects " + factory.ReconnectAttempts
            + " cancels " + factory.CancelAttempts + " hostNull " + (migrator.ReplicationHost is null));
        Assert.Equal(1, factory.CancelAttempts);
        Assert.NotNull(migrator.ReplicationHost);
    }

    [Fact]
    public void ReconnectWindowExpiresReservationsExactlyOnTime()
    {
        ManualTimeProvider clock = new();
        StubHostTransport hostTransport = new();
        var replicationHost = new TransformReplicationHost(
            hostTransport, new NetworkSpawnRegistry(), new SnapshotSettings(), clock);

        // one entity per absent member, owned by their old peer ids before the migration
        EcsWorld world = SceneWorldFactory.CreateWorld(new SceneDocument());
        Entity firstOwned = world.CreateEntity();
        world.AddComponent(firstOwned, new NetworkIdentityComponent(new NetworkEntityId(1)) { OwnerPeerId = 10 });
        Entity secondOwned = world.CreateEntity();
        world.AddComponent(secondOwned, new NetworkIdentityComponent(new NetworkEntityId(2)) { OwnerPeerId = 11 });
        Entity hostOwned = world.CreateEntity();
        world.AddComponent(hostOwned, new NetworkIdentityComponent(new NetworkEntityId(3)) { OwnerPeerId = 12 });

        Guid firstToken = Guid.NewGuid();
        Guid secondToken = Guid.NewGuid();
        Guid hostToken = Guid.NewGuid();
        var plan = new MigrationPlan(Guid.NewGuid(), 2, 4, new[]
        {
            new MigrationMember(firstToken, 10, null),
            new MigrationMember(secondToken, 11, null),
            new MigrationMember(hostToken, 12, null)
        });
        var manifest = new NetworkEntityManifest(
            Array.Empty<NetworkEntityBinding>(),
            Array.Empty<NetworkSpawnEntry>(),
            Array.Empty<SceneObjectId>());
        var window = TimeSpan.FromMilliseconds(900);
        var state = new HostMigrationState(plan, manifest, hostToken, window);

        replicationHost.ResumeFrom(world, state);

        // the two absent members hold reservations; the host's own token does not
        Assert.Equal(2, replicationHost.PendingMemberCount);

        replicationHost.ExpireMigrationReservations();
        Assert.Equal(2, replicationHost.PendingMemberCount);

        clock.Advance(window - TimeSpan.FromMilliseconds(50));
        replicationHost.ExpireMigrationReservations();
        Assert.Equal(2, replicationHost.PendingMemberCount);

        clock.Advance(TimeSpan.FromMilliseconds(100));
        replicationHost.ExpireMigrationReservations();
        Assert.Equal(0, replicationHost.PendingMemberCount);
    }

    private sealed class StubClientTransport : INetworkClientTransport
    {
        public event Action<byte[]>? MessageReceived;

        public event Action<NetworkDisconnectReason>? Disconnected;

        private Action<NetworkSessionState>? _stateChanged;

        public event Action<NetworkSessionState>? StateChanged
        {
            add => _stateChanged += value;
            remove => _stateChanged -= value;
        }

        public NetworkSessionState State => NetworkSessionState.Idle;

        public bool IsConnected => false;

        public bool IsRunning => RunningNow;

        public bool RunningNow { get; set; }

        public int? RoundTripTimeMs => null;

        public NetworkDisconnectReason? LastDisconnectReason => null;

        public Guid MemberToken { get; } = Guid.NewGuid();

        public void RaiseMessage(byte[] payload)
        {
            MessageReceived?.Invoke(payload);
        }

        public void RaiseDisconnected(NetworkDisconnectReason reason)
        {
            Disconnected?.Invoke(reason);
        }

        public void Poll()
        {
        }

        public void Stop()
        {
        }

        public void Send(byte[] payload)
        {
        }

        public void SendSequenced(byte[] payload)
        {
        }

        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }

    }

    private sealed class StubMigrationTransportFactory : IMigrationTransportFactory
    {
        private readonly StubHostTransport _host = new();

        public NetworkSettings Settings => DeterministicMigrationTimingTests.Settings;

        public int ReconnectAttempts { get; private set; }

        public int CancelAttempts { get; private set; }

        public INetworkHostTransport? StartHost(NetworkEndpoint ownEndpoint)
        {
            return _host;
        }

        public void ReconnectAsMember(INetworkClientTransport client, NetworkEndpoint candidate)
        {
            ((StubClientTransport)client).RunningNow = true;
            ReconnectAttempts++;
        }

        public void CancelAttempt(INetworkClientTransport client)
        {
            ((StubClientTransport)client).RunningNow = false;
            CancelAttempts++;
        }

        public void ReportMigrationFailed(INetworkClientTransport client)
        {
        }
    }

    private sealed class StubHostTransport : INetworkHostTransport
    {
        private Action<int>? _peerConnected;

        public event Action<int>? PeerConnected
        {
            add => _peerConnected += value;
            remove => _peerConnected -= value;
        }

        private Action<int, NetworkDisconnectReason>? _peerDisconnected;

        public event Action<int, NetworkDisconnectReason>? PeerDisconnected
        {
            add => _peerDisconnected += value;
            remove => _peerDisconnected -= value;
        }

        private Action<int, byte[]>? _messageReceived;

        public event Action<int, byte[]>? MessageReceived
        {
            add => _messageReceived += value;
            remove => _messageReceived -= value;
        }

        public bool IsRunning => true;

        public IReadOnlyCollection<int> PeerIds => Array.Empty<int>();

        public void Poll()
        {
        }

        public void Send(int peerId, byte[] payload)
        {
        }

        public void SendSequenced(int peerId, byte[] payload)
        {
        }

        public void Broadcast(byte[] payload)
        {
        }

        public void BroadcastAndFlush(byte[] payload, TimeSpan timeout)
        {
        }

        public int GetMaxSequencedPayloadSize(int peerId)
        {
            return 1024;
        }

        public int? GetRoundTripTimeMs(int peerId)
        {
            return null;
        }

        public NetworkMember? GetMember(int peerId)
        {
            return null;
        }

        public void PrepareHandOver(MigrationPlan plan)
        {
        }

        public void Kick(int peerId)
        {
        }

        public void Stop()
        {
        }

        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }

    }
}
