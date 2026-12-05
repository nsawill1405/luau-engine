using System.Diagnostics;
using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed class HostMigrator : IDisposable
{
    private readonly TransformReplicationClient _replicationClient;
    private readonly NetworkClient _client;
    private readonly EcsWorld _world;
    private readonly NetworkSpawnRegistry _spawnRegistry;
    private readonly SnapshotSettings _snapshotSettings;
    private readonly NetworkSettings _settings;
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
    {
        ArgumentNullException.ThrowIfNull(replicationClient);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(spawnRegistry);
        ArgumentNullException.ThrowIfNull(snapshotSettings);
        _replicationClient = replicationClient;
        _client = replicationClient.Client;
        _world = world;
        _spawnRegistry = spawnRegistry;
        _snapshotSettings = snapshotSettings;
        _settings = _client.Settings;
        _replicationClient.IsMigrationEnabled = true;
        _replicationClient.MigrationRequested += HandleMigrationRequested;
    }

    public event Action? MigrationStarted;

    public event Action<bool>? MigrationCompleted;

    public event Action? MigrationFailed;

    public HostMigrationPhase Phase { get; private set; } = HostMigrationPhase.Client;

    public bool IsMigrating => Phase == HostMigrationPhase.Migrating;

    public NetworkHost? Host { get; private set; }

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
        _startedAt = Stopwatch.GetTimestamp();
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
                BecomeHost();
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
            if (Stopwatch.GetElapsedTime(_startedAt) < slotEnd)
            {
                EnsureConnecting(candidate);
                return;
            }

            if (_client.IsRunning)
            {
                _client.Stop();
            }

            _candidateIndex++;
            _lastAttemptAt = 0;
        }
    }

    private void EnsureConnecting(MigrationMember candidate)
    {
        if (_client.IsRunning || candidate.MigrationPort is not { } port)
        {
            return;
        }

        var retryDelay = TimeSpan.FromMilliseconds(_settings.ReconnectDelayMs);
        if (_lastAttemptAt != 0 && Stopwatch.GetElapsedTime(_lastAttemptAt) < retryDelay)
        {
            return;
        }

        _lastAttemptAt = Stopwatch.GetTimestamp();
        _client.ReconnectAsMember(candidate.Address, port);
    }

    private void BecomeHost()
    {
        if (_plan == null ||
            _manifest == null ||
            _settings.MigrationListenPort is not { } port ||
            !ReferenceEquals(_replicationClient.World, _world))
        {
            Fail();
            return;
        }

        var host = new NetworkHost(_settings);
        var replicationHost = new TransformReplicationHost(host, _spawnRegistry, _snapshotSettings);
        try
        {
            host.Start(port, _client.ConnectionKey, _client.ProtocolVersion);
        }
        catch (InvalidOperationException)
        {
            host.Dispose();
            Fail();
            return;
        }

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
        _client.ReportMigrationFailed();
        MigrationFailed?.Invoke();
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
