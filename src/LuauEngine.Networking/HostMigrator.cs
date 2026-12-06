using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed class HostMigrator : IDisposable
{
    private readonly TransformReplicationClient _replicationClient;
    private readonly INetworkClientTransport _client;
    private readonly IMigrationTransportFactory _transportFactory;
    private readonly EcsWorld _world;
    private readonly NetworkSpawnRegistry _spawnRegistry;
    private readonly SnapshotSettings _snapshotSettings;
    private readonly NetworkSettings _settings;
    private readonly TimeProvider _timeProvider;
    private MigrationPlan? _plan;
    private NetworkEntityManifest? _manifest;
    private IReadOnlyList<MigrationMember> _successors = Array.Empty<MigrationMember>();
    private int _candidateIndex;
    private long _startedAt;
    private long _lastAttemptAt;

    public HostMigrator(
        TransformReplicationClient replicationClient,
        EcsWorld world,
        NetworkSpawnRegistry spawnRegistry)
        : this(replicationClient, world, spawnRegistry, new SnapshotSettings())
    {
    }

    public HostMigrator(
        TransformReplicationClient replicationClient,
        EcsWorld world,
        NetworkSpawnRegistry spawnRegistry,
        SnapshotSettings snapshotSettings)
        : this(replicationClient, world, spawnRegistry, snapshotSettings, CreateDefaultFactory(replicationClient))
    {
    }

    public HostMigrator(
        TransformReplicationClient replicationClient,
        EcsWorld world,
        NetworkSpawnRegistry spawnRegistry,
        SnapshotSettings snapshotSettings,
        IMigrationTransportFactory transportFactory,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(replicationClient);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(spawnRegistry);
        ArgumentNullException.ThrowIfNull(snapshotSettings);
        ArgumentNullException.ThrowIfNull(transportFactory);
        _replicationClient = replicationClient;
        _client = replicationClient.Client;
        _transportFactory = transportFactory;
        _world = world;
        _spawnRegistry = spawnRegistry;
        _snapshotSettings = snapshotSettings;
        _settings = transportFactory.Settings;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _replicationClient.IsMigrationEnabled = true;
        _replicationClient.MigrationRequested += HandleMigrationRequested;
    }

    public event Action? MigrationStarted;

    public event Action<bool>? MigrationCompleted;

    public event Action? MigrationFailed;

    public HostMigrationPhase Phase { get; private set; } = HostMigrationPhase.Client;

    public bool IsMigrating => Phase == HostMigrationPhase.Migrating;

    public INetworkHostTransport? Host { get; private set; }

    public TransformReplicationHost? ReplicationHost { get; private set; }

    // call this in place of NetworkClient.Poll so whichever transport is live gets polled
    public void Poll()
    {
        if (Phase == HostMigrationPhase.Host)
        {
            Host?.Poll();
            ReplicationHost?.ExpireMigrationReservations();
            return;
        }

        _client.Poll();
        if (Phase == HostMigrationPhase.Migrating)
        {
            StepMigration();
        }
    }

    public void Dispose()
    {
        _replicationClient.MigrationRequested -= HandleMigrationRequested;
        _replicationClient.IsMigrationEnabled = false;
        Host?.Dispose();
        Host = null;
        ReplicationHost = null;
    }

    private void HandleMigrationRequested()
    {
        _plan = _replicationClient.MigrationPlan;
        _manifest = _replicationClient.MigrationManifest;
        _successors = _plan?.Successors ?? Array.Empty<MigrationMember>();
        _candidateIndex = 0;
        _startedAt = _timeProvider.GetTimestamp();
        _lastAttemptAt = 0;
        Phase = HostMigrationPhase.Migrating;
        MigrationStarted?.Invoke();
    }

    // candidate i gets the slot from i to i + 1 candidate timeouts after the host was lost
    private void StepMigration()
    {
        while (Phase == HostMigrationPhase.Migrating)
        {
            if (_candidateIndex >= _successors.Count)
            {
                Fail();
                return;
            }

            var candidate = _successors[_candidateIndex];
            if (candidate.MemberToken == _client.MemberToken)
            {
                BecomeHost(candidate);
                return;
            }

            if (_client.IsConnected)
            {
                if (_replicationClient.IsSessionReady)
                {
                    Complete();
                }

                return;
            }

            var slotEndMs = (_candidateIndex + 1) * (double)_settings.MigrationCandidateTimeoutMs;
            var slotEnd = TimeSpan.FromMilliseconds(slotEndMs);
            if (_timeProvider.GetElapsedTime(_startedAt) < slotEnd)
            {
                EnsureConnecting(candidate);
                return;
            }

            if (_client.IsRunning)
            {
                _transportFactory.CancelAttempt(_client);
            }

            _candidateIndex++;
            _lastAttemptAt = 0;
        }
    }

    private void EnsureConnecting(MigrationMember candidate)
    {
        if (_client.IsRunning || candidate.Endpoint is not { } endpoint)
        {
            return;
        }

        var retryDelay = TimeSpan.FromMilliseconds(_settings.ReconnectDelayMs);
        if (_lastAttemptAt != 0 && _timeProvider.GetElapsedTime(_lastAttemptAt) < retryDelay)
        {
            return;
        }

        _lastAttemptAt = _timeProvider.GetTimestamp();
        _transportFactory.ReconnectAsMember(_client, endpoint);
    }

    private void BecomeHost(MigrationMember self)
    {
        if (_plan == null ||
            _manifest == null ||
            self.Endpoint is not { } ownEndpoint ||
            !ReferenceEquals(_replicationClient.World, _world))
        {
            Fail();
            return;
        }

        var host = _transportFactory.StartHost(ownEndpoint);
        if (host == null)
        {
            Fail();
            return;
        }

        var replicationHost = new TransformReplicationHost(host, _spawnRegistry, _snapshotSettings, _timeProvider);

        // the window covers every earlier slot so the slowest member can still reach us
        var reconnectWindowMs = (_successors.Count + 1) * (double)_settings.MigrationCandidateTimeoutMs;
        var migrationState = new HostMigrationState(
            _plan,
            _manifest,
            _client.MemberToken,
            TimeSpan.FromMilliseconds(reconnectWindowMs));
        _replicationClient.EndMigration(becameHost: true);
        replicationHost.ResumeFrom(_world, migrationState);
        Host = host;
        ReplicationHost = replicationHost;
        Phase = HostMigrationPhase.Host;
        ClearMigration();
        MigrationCompleted?.Invoke(true);
    }

    private void Complete()
    {
        Phase = HostMigrationPhase.Client;
        ClearMigration();
        _replicationClient.EndMigration(becameHost: false);
        MigrationCompleted?.Invoke(false);
    }

    private void Fail()
    {
        Phase = HostMigrationPhase.Client;
        ClearMigration();
        _replicationClient.EndMigration(becameHost: false);
        _transportFactory.ReportMigrationFailed(_client);
        MigrationFailed?.Invoke();
    }

    private static IMigrationTransportFactory CreateDefaultFactory(TransformReplicationClient replicationClient)
    {
        ArgumentNullException.ThrowIfNull(replicationClient);
        if (replicationClient.Client is not NetworkClient networkClient)
        {
            throw new ArgumentException(
                "Pass a migration transport factory for clients that are not a NetworkClient.",
                nameof(replicationClient));
        }

        return new LiteNetLibMigrationTransportFactory(networkClient);
    }

    private void ClearMigration()
    {
        _plan = null;
        _manifest = null;
        _successors = Array.Empty<MigrationMember>();
        _candidateIndex = 0;
        _lastAttemptAt = 0;
    }
}
