namespace LuauEngine.Networking;

public sealed partial class NetworkClient
{
    internal NetworkSettings Settings => _settings;

    internal string ConnectionKey => _connectionKey;

    internal int ProtocolVersion => _protocolVersion;

    // joins a successor host as the same session member so it can hand back our entities
    internal void ReconnectAsMember(string host, int port)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        var manager = StartSession(_connectionKey, _protocolVersion);
        manager.Connect(host, port, CreateConnectionData());
    }

    internal void ReportMigrationFailed()
    {
        if (IsRunning)
        {
            ResetSession();
            SetState(NetworkSessionState.Idle);
        }

        LastDisconnectReason = NetworkDisconnectReason.MigrationFailed;
        Disconnected?.Invoke(NetworkDisconnectReason.MigrationFailed);
    }
}
