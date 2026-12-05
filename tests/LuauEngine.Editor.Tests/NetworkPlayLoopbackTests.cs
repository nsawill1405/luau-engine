using LuauEngine.Assets;
using LuauEngine.Audio;
using LuauEngine.Gameplay;
using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

// full in-process encrypted host + client session over loopback, driven through real PlaySessions
public sealed class NetworkPlayLoopbackTests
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
    public void HostAndClientPlayASharedSession()
    {
        using TempAssetProject project = new();
        string scriptPath = "scripts/mover.luau";
        project.WriteAsset(scriptPath, MoverScript);
        AssetDatabase assets = new(project.RootPath);
        assets.Refresh();
        bool found = assets.TryGetId("assets/" + scriptPath, out AssetId scriptId);
        Assert.True(found);

        SceneDocument document = BuildScene(scriptId.ToString());
        NetworkPlayerTemplate template = NetworkPlayerTemplate.Extract(document)!;
        Assert.NotNull(template);

        JoinCode joinCode = JoinCode.Generate();
        List<ScriptLogEntry> hostLogs = new();
        List<ScriptLogEntry> clientLogs = new();
        EcsWorld hostWorld = SceneWorldFactory.CreateWorld(document);
        EcsWorld clientWorld = SceneWorldFactory.CreateWorld(document);
        using PlaySession host = new(
            hostWorld,
            assets,
            AudioOutput.Silent,
            hostLogs.Add,
            NetworkPlayOptions.Host(0, joinCode, template));
        host.Start();
        int hostPort = host.HostPort!.Value;
        using PlaySession client = new(
            clientWorld,
            assets,
            AudioOutput.Silent,
            clientLogs.Add,
            NetworkPlayOptions.Client("127.0.0.1", hostPort, joinCode, template));
        client.Start();

        // the client joins, owns its spawned Player 2, and the host sees the peer
        PumpBoth(host, client, () =>
            client.ClientReplication?.OwnedNetworkId != null && host.HostPeerCount == 1);

        Entity clientOwned = FindOwnedEntity(clientWorld, client.ClientReplication!.LocalPeerId!.Value);
        Assert.Contains(clientWorld.Query<NetworkIdentityComponent>(),
            pair => pair.Item2.OwnerPeerId == client.ClientReplication.LocalPeerId);

        // the client walks right and jumps; the host's Player 2 copy moves and the jump lands in state
        client.Input.KeyDown(Runtime.Key.D);
        client.Input.KeyDown(Runtime.Key.Space);
        PumpBoth(host, client, () =>
        {
            Entity? hostPuppet = TryFindSpawnedPuppet(hostWorld);
            if (hostPuppet is null)
            {
                return false;
            }

            TransformComponent transform = hostWorld.GetComponent<TransformComponent>(hostPuppet.Value);
            return transform.Position.X > 0.3;
        }, frames: 400);

        client.Input.KeyUp(Runtime.Key.Space);
        Entity hostPlayer2 = FindSpawnedPuppet(hostWorld);
        double hostX = hostWorld.GetComponent<TransformComponent>(hostPlayer2).Position.X;
        Assert.True(hostX > 0.3, "host Player 2 moved right, x " + hostX);

        // replicated transform arrives on the client: its local copy follows the host position
        PumpBoth(host, client, () =>
        {
            TransformComponent clientTransform = clientWorld.GetComponent<TransformComponent>(clientOwned);
            return clientTransform.Position.X > 0.2;
        }, frames: 400);

        // shared state replicates: the jump counter the host script wrote shows up on the client
        PumpBoth(host, client, () => clientJumpCount(client) >= 1, frames: 400);
        Assert.True(clientJumpCount(client) >= 1, "client sees replicated jump count");

        // the client leaving destroys its Player 2 on the host
        client.Input.KeyUp(Runtime.Key.D);
        client.Dispose();
        PumpHost(host, () => !hostWorld.Entities.Contains(hostPlayer2), frames: 400);
        Assert.DoesNotContain(hostPlayer2, hostWorld.Entities);
    }

    [Fact]
    public void RejoiningAfterALeaveReusesTheFreedSlot()
    {
        using TempAssetProject project = new();
        project.WriteAsset("scripts/mover.luau", MoverScript);
        AssetDatabase assets = new(project.RootPath);
        assets.Refresh();
        bool found = assets.TryGetId("assets/scripts/mover.luau", out AssetId scriptId);
        Assert.True(found);

        SceneDocument document = BuildScene(scriptId.ToString());
        NetworkPlayerTemplate template = NetworkPlayerTemplate.Extract(document)!;
        JoinCode joinCode = JoinCode.Generate();
        List<ScriptLogEntry> hostLogs = new();
        EcsWorld hostWorld = SceneWorldFactory.CreateWorld(document);
        using PlaySession host = new(
            hostWorld,
            assets,
            AudioOutput.Silent,
            hostLogs.Add,
            NetworkPlayOptions.Host(0, joinCode, template));
        host.Start();
        int hostPort = host.HostPort!.Value;

        // two clients join: slots 0 and 1, two metres apart on x
        PlaySession clientA = StartClient(document, assets, joinCode, hostPort);
        PumpBoth(host, clientA, () => host.HostPeerCount == 1);
        PlaySession clientB = StartClient(document, assets, joinCode, hostPort);
        PumpBoth(host, clientB, () => host.HostPeerCount == 2, frames: 400);

        double firstX = SpawnedPuppetPositions(hostWorld).Order().First();
        double secondX = SpawnedPuppetPositions(hostWorld).Order().Last();
        Assert.Equal(0.0, firstX, 3);
        Assert.Equal(2.0, secondX, 3);

        // the first client leaves and a third joins: it must reuse slot 0, not land on slot 1
        clientA.Dispose();
        PumpHost(host, () => host.HostPeerCount == 1, frames: 400);
        PlaySession clientC = StartClient(document, assets, joinCode, hostPort);
        PumpBoth(host, clientC, () => host.HostPeerCount == 2, frames: 400);

        List<double> positions = SpawnedPuppetPositions(hostWorld).Order().ToList();
        Assert.Equal(2, positions.Count);
        Assert.Equal(0.0, positions[0], 3);
        Assert.Equal(2.0, positions[1], 3);

        clientC.Dispose();
        clientB.Dispose();
    }

    private static PlaySession StartClient(SceneDocument document, AssetDatabase assets, JoinCode joinCode, int port)
    {
        EcsWorld clientWorld = SceneWorldFactory.CreateWorld(document);
        PlaySession client = new(
            clientWorld,
            assets,
            AudioOutput.Silent,
            _ => { },
            NetworkPlayOptions.Client("127.0.0.1", port, joinCode, NetworkPlayerTemplate.Extract(document)!));
        client.Start();
        return client;
    }

    private static List<double> SpawnedPuppetPositions(EcsWorld world)
    {
        List<double> positions = new();
        foreach ((Entity entity, NetworkSpawnComponent _) in world.Query<NetworkSpawnComponent>())
        {
            positions.Add(world.GetComponent<TransformComponent>(entity).Position.X);
        }

        return positions;
    }

    private static Entity FindSpawnedPuppet(EcsWorld world)
    {
        return TryFindSpawnedPuppet(world)
            ?? throw new InvalidOperationException("No spawned player entity in this world.");
    }

    private static Entity? TryFindSpawnedPuppet(EcsWorld world)
    {
        foreach ((Entity entity, NetworkSpawnComponent _) in world.Query<NetworkSpawnComponent>())
        {
            return entity;
        }

        return null;
    }

    private static double clientJumpCount(PlaySession client)
    {
        if (client.Scripts is null)
        {
            return 0.0;
        }

        return client.Scripts.SharedState.TryGetValue("jumps", out object? value) && value is double number
            ? number
            : 0.0;
    }

    private static SceneDocument BuildScene(string scriptAssetId)
    {
        SceneDocument document = new();
        SceneObject hostPlayer = document.CreateObject("Player");
        hostPlayer.AddComponent(new TransformComponent { Position = new Vector3(0.0, 0.0, 0.0) });
        hostPlayer.AddComponent(new ScriptComponent { ScriptAssetId = scriptAssetId });
        hostPlayer.AddComponent(new NetworkReplicationComponent());

        SceneObject template = document.CreateObject("Player 2");
        template.AddComponent(new TransformComponent { Position = new Vector3(0.0, 0.0, 2.0) });
        template.AddComponent(new ScriptComponent { ScriptAssetId = scriptAssetId });
        template.AddComponent(new NetworkReplicationComponent());
        template.AddComponent(new NetworkPlayerComponent());
        return document;
    }

    private static Entity FindOwnedEntity(EcsWorld world, int peerId)
    {
        foreach ((Entity entity, NetworkIdentityComponent identity) in world.Query<NetworkIdentityComponent>())
        {
            if (identity.OwnerPeerId == peerId)
            {
                return entity;
            }
        }

        throw new InvalidOperationException("No entity owned by peer " + peerId + " in this world.");
    }

    private static void PumpBoth(PlaySession host, PlaySession client, Func<bool> done, int frames = 300)
    {
        for (int frame = 0; frame < frames && !done(); frame++)
        {
            host.Tick(FrameSeconds);
            client.Tick(FrameSeconds);
            Thread.Sleep(4);
        }

        Assert.True(done(), "timed out waiting for the networked session");
    }

    private static void PumpHost(PlaySession host, Func<bool> done, int frames = 300)
    {
        for (int frame = 0; frame < frames && !done(); frame++)
        {
            host.Tick(FrameSeconds);
            Thread.Sleep(4);
        }

        Assert.True(done(), "timed out waiting for the host");
    }
}
