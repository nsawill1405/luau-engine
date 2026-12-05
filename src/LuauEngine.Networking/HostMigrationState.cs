namespace LuauEngine.Networking;

public sealed record HostMigrationState(
    MigrationPlan Plan,
    NetworkEntityManifest Manifest,
    Guid HostMemberToken,
    TimeSpan ReconnectWindow);
