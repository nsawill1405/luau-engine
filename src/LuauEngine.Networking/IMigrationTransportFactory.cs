namespace LuauEngine.Networking;

// lets HostMigrator take over or reconnect without knowing which transport carries the session
public interface IMigrationTransportFactory
{
    // the candidate slot length and the retry delay between attempts come from here
    NetworkSettings Settings { get; }

    // starts this member's host transport for the endpoint the plan recorded for it, or null when it cannot
    INetworkHostTransport? StartHost(NetworkEndpoint ownEndpoint);

    // points the existing client transport at a candidate host as the same session member
    void ReconnectAsMember(INetworkClientTransport client, NetworkEndpoint candidate);

    // gives up on the current candidate without leaving the session for good
    void CancelAttempt(INetworkClientTransport client);

    void ReportMigrationFailed(INetworkClientTransport client);
}
