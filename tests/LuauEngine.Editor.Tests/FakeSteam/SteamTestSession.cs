using LuauEngine.Networking;
using LuauEngine.Networking.Steam;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

// a Steam lobby host plus members over the fake Steam network, pumped on the test thread
internal sealed class SteamTestSession : IDisposable
{
    public static readonly NetworkSettings Settings = new(
        DisconnectTimeoutMs: 1000,
        PingIntervalMs: 200,
        ReconnectDelayMs: 50,
        MigrationCandidateTimeoutMs: 800);

    public static readonly SteamLobbyOptions LobbyOptions = new(SceneName: "steam-test");

    public SteamTestSession(params bool[] canBecomeHost)
    {
        Scene = CreateScene();
        HostPlatform = Network.CreatePlatform("Host");
        HostUser = FakeSteamNetwork.UserOf(HostPlatform);
        HostWorld = SceneWorldFactory.CreateWorld(Scene);
        Host = new SteamLobbyHost(HostPlatform, LobbyOptions);
        ReplicationHost = new TransformReplicationHost(Host, MigrationTestSession.CreateAvatarRegistry());
        Members = canBecomeHost
            .Select((canHost, index) => new SteamTestMember(Network, "Member " + index, Scene, canHost))
            .ToList();
    }

    public FakeSteamNetwork Network { get; } = new();

    public SceneDocument Scene { get; }

    public SteamPlatform HostPlatform { get; }

    public FakeSteamBackend HostUser { get; }

    public EcsWorld HostWorld { get; }

    public SteamLobbyHost Host { get; }

    public TransformReplicationHost ReplicationHost { get; }

    public IReadOnlyList<SteamTestMember> Members { get; }

    public bool IsHostLive { get; set; } = true;

    public FakeSteamLobby Lobby => Network.Lobbies[Host.LobbyId];

    // binds the scene, creates the lobby, joins every member in order and hands each one an avatar
    public void StartWithAvatars()
    {
        ReplicationHost.BindScene(HostWorld);
        Host.Start(TransformReplicationMessages.ProtocolVersion);
        PumpUntil(() => Host.LobbyId != 0);
        foreach (var member in Members)
        {
            member.Client.JoinLobby(Host.LobbyId, TransformReplicationMessages.ProtocolVersion);
            PumpUntil(() => member.Replication.IsSessionReady);
        }

        foreach (var member in Members)
        {
            var peerId = member.Replication.LocalPeerId!.Value;
            ReplicationHost.Spawn("avatar", new Vector3(peerId, 0.0, 0.0), Vector3.Zero, peerId);
        }

        PumpUntil(() => Members.All(member =>
            member.Replication.OwnedNetworkId != null &&
            member.Replication.MigrationPlan?.Members.Count == Members.Count));
    }

    public void PumpUntil(Func<bool> completed)
    {
        PumpUntil(completed, TimeSpan.FromSeconds(4));
    }

    public void PumpUntil(Func<bool> completed, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow.Add(timeout);
        while (!completed() && DateTime.UtcNow < deadline)
        {
            PumpOnce();
        }

        Assert.True(completed(), "Timed out waiting for the Steam session.");
    }

    public void Dispose()
    {
        foreach (var member in Members)
        {
            member.Dispose();
        }

        Host.Dispose();
        HostPlatform.Dispose();
    }

    private void PumpOnce()
    {
        if (IsHostLive)
        {
            Host.Poll();
        }

        foreach (var member in Members.Where(member => member.IsLive))
        {
            member.Migrator.Poll();
        }

        Thread.Sleep(1);
    }

    private static SceneDocument CreateScene()
    {
        var scene = new SceneDocument();
        foreach (var name in new[] { "Crate", "Barrel" })
        {
            var sceneObject = scene.CreateObject(name);
            sceneObject.AddComponent(new TransformComponent());
            sceneObject.AddComponent(new NetworkReplicationComponent());
        }

        return scene;
    }
}
