using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed partial class TransformReplicationClient
{
    private bool _hostLeaving;
    private bool _migrationRequested;

    public MigrationPlan? MigrationPlan { get; private set; }

    public bool IsMigrating { get; private set; }

    internal INetworkClientTransport Client => _client;

    internal EcsWorld? World => _manifestReconciler.World;

    internal bool IsMigrationEnabled { get; set; }

    internal NetworkEntityManifest? MigrationManifest { get; private set; }

    internal event Action? MigrationRequested;

    internal void EndMigration(bool becameHost)
    {
        IsMigrating = false;
        MigrationManifest = null;
        if (!becameHost)
        {
            return;
        }

        // the resumed host owns the world now so this client must not destroy anything later
        _manifestReconciler.ForgetSession();
        MigrationPlan = null;
    }

    private bool TryHandleMigrationMessage(byte[] payload)
    {
        if (payload[0] == MigrationMessages.MigrationPlanType)
        {
            MigrationPlan = MigrationMessages.ReadMigrationPlan(payload);
            return true;
        }

        if (payload[0] == MigrationMessages.HostLeavingType)
        {
            MigrationMessages.ReadHostLeaving(payload);
            _hostLeaving = true;
            return true;
        }

        return false;
    }

    // returns true when the world has to survive this disconnect for a migration
    private bool BeginMigrationIfHostLost(NetworkDisconnectReason reason)
    {
        if (IsMigrating)
        {
            return true;
        }

        // a host that said goodbye properly or went silent can be replaced but kicks and rejections cannot
        var hostLeft = _hostLeaving && reason == NetworkDisconnectReason.HostShutdown;
        var hostLost = hostLeft || reason == NetworkDisconnectReason.Timeout;
        _hostLeaving = false;
        var canMigrate = IsMigrationEnabled && hostLost && MigrationPlan != null && _manifest != null;
        if (!canMigrate)
        {
            MigrationPlan = null;
            return false;
        }

        MigrationManifest = _manifest;
        IsMigrating = true;
        _migrationRequested = true;
        return true;
    }

    private void RaiseMigrationRequested()
    {
        if (!_migrationRequested)
        {
            return;
        }

        _migrationRequested = false;
        MigrationRequested?.Invoke();
    }
}
