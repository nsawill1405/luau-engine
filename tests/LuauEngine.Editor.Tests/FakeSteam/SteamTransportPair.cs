using LuauEngine.Networking;
using LuauEngine.Networking.Steam;
using Xunit;

namespace LuauEngine.Editor.Tests;

// a bare Steam lobby host and client without replication, for transport-level checks
internal sealed class SteamTransportPair : IDisposable
{
    public SteamTransportPair()
    {
        HostPlatform = Network.CreatePlatform("Host");
        ClientPlatform = Network.CreatePlatform("Client");
        Host = new SteamLobbyHost(HostPlatform, new SteamLobbyOptions(SceneName: "pair"));
        Client = new SteamLobbyClient(ClientPlatform, SteamTestSession.Settings, canBecomeHost: true);
    }

    public FakeSteamNetwork Network { get; } = new();

    public SteamPlatform HostPlatform { get; }

    public SteamPlatform ClientPlatform { get; }

    public FakeSteamBackend HostUser => FakeSteamNetwork.UserOf(HostPlatform);

    public SteamLobbyHost Host { get; }

    public SteamLobbyClient Client { get; }

    public void StartHost()
    {
        Host.Start(TransformReplicationMessages.ProtocolVersion);
        PumpUntil(() => Host.LobbyId != 0);
    }

    public void Connect()
    {
        StartHost();
        Client.JoinLobby(Host.LobbyId, TransformReplicationMessages.ProtocolVersion);
        PumpUntil(() => Client.IsConnected && Host.PeerIds.Count == 1);
    }

    public void PumpUntil(Func<bool> completed)
    {
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (!completed() && DateTime.UtcNow < deadline)
        {
            PumpFor(1);
        }

        Assert.True(completed(), "Timed out waiting for the Steam transports.");
    }

    public void PumpFor(int iterations)
    {
        for (var index = 0; index < iterations; index++)
        {
            Host.Poll();
            Client.Poll();
            Thread.Sleep(1);
        }
    }

    public void Dispose()
    {
        Client.Dispose();
        Host.Dispose();
        ClientPlatform.Dispose();
        HostPlatform.Dispose();
    }
}
