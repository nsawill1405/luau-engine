using LuauEngine.Assets;
using LuauEngine.Audio;
using LuauEngine.Gameplay;
using LuauEngine.Networking.Steam;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

// real PlaySessions on the Steam transports, with every Steam user simulated in process
public sealed class SteamPlaySessionTests
{
    private const double FrameSeconds = 1.0 / 60.0;

    private const string MoverScript = """
        local Script = {}

        function Script:fixed_update(dt)
            local move = net.axis(self.entity, "move")
            transform.translate(self.entity, vector.create(move.x * dt * 3, 0, 0))
            if net.action_pressed(self.entity, "jump") then
                state.set("jumps", (state.get("jumps") or 0) + 1)
            end
        end

        return Script
        """;

    [Fact]
    public void SteamHostAndClientPlayAndMigrateInPlace()
    {
        using TempAssetProject project = new();
        project.WriteAsset("scripts/mover.luau", MoverScript);
        AssetDatabase assets = new(project.RootPath);
        assets.Refresh();
        Assert.True(assets.TryGetId("assets/scripts/mover.luau", out AssetId scriptId));
        SceneDocument document = BuildScene(scriptId.ToString());
        NetworkPlayerTemplate template = NetworkPlayerTemplate.Extract(document)!;

        FakeSteamNetwork network = new();
        using SteamPlatform hostPlatform = network.CreatePlatform("Host");
        using SteamPlatform clientPlatform = network.CreatePlatform("Client");
        SteamLobbyOptions lobby = new(SceneName: "steam-play");
        PlaySession host = new(
            SceneWorldFactory.CreateWorld(document),
            assets,
            AudioOutput.Silent,
            _ => { },
            NetworkPlayOptions.SteamHost(hostPlatform, lobby, template));
        host.Start();
        Pump(new[] { host }, () => host.SteamLobbyId != 0);

        EcsWorld clientWorld = SceneWorldFactory.CreateWorld(document);
        using PlaySession client = new(
            clientWorld,
            assets,
            AudioOutput.Silent,
            _ => { },
            NetworkPlayOptions.SteamClient(clientPlatform, host.SteamLobbyId, template));
        client.Start();
        Pump(new[] { host, client }, () => client.ClientReplication?.OwnedNetworkId != null && host.HostPeerCount == 1);

        Assert.Equal(NetworkTransportKind.Steam, client.NetworkTransport);
        Assert.Equal(host.SteamLobbyId, client.SteamLobbyId);
        Assert.NotNull(client.Migrator);
        Assert.Equal(20, client.NetworkPingMs);

        client.Input.KeyDown(Runtime.Key.Space);
        Pump(new[] { host, client }, () => JumpCount(client) >= 1);
        client.Input.KeyUp(Runtime.Key.Space);

        ulong lobbyId = host.SteamLobbyId;
        Assert.True(host.TryLeaveWithMigration());
        host.Dispose();
        Pump(new[] { client }, () => client.NetworkMode == NetworkPlayMode.Host);

        Assert.Equal(lobbyId, client.SteamLobbyId);
        Assert.Equal(0, client.HostPeerCount);
        Assert.Equal(clientPlatform.LocalSteamId, network.Lobbies[lobbyId].OwnerSteamId);
        Assert.True(JumpCount(client) >= 1);
    }

    private static double JumpCount(PlaySession session)
    {
        if (session.Scripts is null)
        {
            return 0.0;
        }

        return session.Scripts.SharedState.TryGetValue("jumps", out object? value) && value is double number
            ? number
            : 0.0;
    }

    private static void Pump(IReadOnlyList<PlaySession> sessions, Func<bool> done)
    {
        for (int frame = 0; frame < 600 && !done(); frame++)
        {
            foreach (PlaySession session in sessions)
            {
                session.Tick(FrameSeconds);
            }

            Thread.Sleep(2);
        }

        Assert.True(done(), "timed out waiting for the Steam play session");
    }

    private static SceneDocument BuildScene(string scriptAssetId)
    {
        SceneDocument document = new();
        SceneObject hostPlayer = document.CreateObject("Player");
        hostPlayer.AddComponent(new TransformComponent());
        hostPlayer.AddComponent(new ScriptComponent { ScriptAssetId = scriptAssetId });
        hostPlayer.AddComponent(new NetworkReplicationComponent());

        SceneObject template = document.CreateObject("Player 2");
        template.AddComponent(new TransformComponent { Position = new Vector3(0.0, 0.0, 2.0) });
        template.AddComponent(new ScriptComponent { ScriptAssetId = scriptAssetId });
        template.AddComponent(new NetworkReplicationComponent());
        template.AddComponent(new NetworkPlayerComponent());
        return document;
    }
}
