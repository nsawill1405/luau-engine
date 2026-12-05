using LuauEngine.Assets;
using LuauEngine.Audio;
using LuauEngine.Gameplay;
using LuauEngine.Networking;
using LuauEngine.Physics;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

// owner-authoritative replication end to end: the owning client simulates its player locally,
// the host validates and redistributes, over-fast updates are clamped and corrected
public sealed class OwnerAuthorityTests
{
    private const double FrameSeconds = 1.0 / 60.0;

    private const string MoverScript = """
        local Script = {}

        function Script:fixed_update(dt)
            local move = net.axis(self.entity, "move")
            transform.translate(self.entity, vector.create(move.x * dt * 3, 0, 0))
        end

        return Script
        """;

    [Fact]
    public void OwnerClientSimulatesItsPlayerLocallyAndTheHostFollows()
    {
        using TempAssetProject project = new();
        project.WriteAsset("scripts/mover.luau", MoverScript);
        AssetDatabase assets = new(project.RootPath);
        assets.Refresh();
        Assert.True(assets.TryGetId("assets/scripts/mover.luau", out AssetId scriptId));

        SceneDocument document = BuildOwnerScene(scriptId.ToString());
        NetworkPlayerTemplate template = NetworkPlayerTemplate.Extract(document)!;
        JoinCode joinCode = JoinCode.Generate();
        EcsWorld hostWorld = SceneWorldFactory.CreateWorld(document);
        EcsWorld clientWorld = SceneWorldFactory.CreateWorld(document);
        using PlaySession host = new(
            hostWorld, assets, AudioOutput.Silent, _ => { },
            NetworkPlayOptions.Host(0, joinCode, template));
        host.Start();
        using PlaySession client = new(
            clientWorld, assets, AudioOutput.Silent, _ => { },
            NetworkPlayOptions.Client("127.0.0.1", host.HostPort!.Value, joinCode, template));
        client.Start();

        PumpBoth(host, client, () =>
            client.ClientReplication?.OwnedNetworkId != null && host.HostPeerCount == 1);

        Entity clientOwned = FindOwnedEntity(clientWorld, client.ClientReplication!.LocalPeerId!.Value);

        // same fixed step, no round trip: the client presses right and its own player moves at once,
        // before the host even ticks
        client.Input.KeyDown(Runtime.Key.D);
        client.Tick(FrameSeconds);
        double localX = clientWorld.GetComponent<TransformComponent>(clientOwned).Position.X;
        Assert.True(localX > 0.01, "client player moved locally in one step, x " + localX);

        // the host does not run the owner's script: its copy only moves once owner states arrive
        PumpBoth(host, client, () =>
        {
            Entity? puppet = TryFindSpawnedPuppet(hostWorld);
            return puppet is not null &&
                hostWorld.GetComponent<TransformComponent>(puppet.Value).Position.X > 0.05;
        }, frames: 400);

        // the host never overwrites the client's own simulation with snapshots
        client.Input.KeyUp(Runtime.Key.D);
        PumpBoth(host, client, 30);
        double clientX = clientWorld.GetComponent<TransformComponent>(clientOwned).Position.X;
        double hostX = hostWorld.GetComponent<TransformComponent>(FindSpawnedPuppet(hostWorld)).Position.X;
        Assert.Equal(clientX, hostX, 0.05);

        // the scene player is host-authoritative: client input must not move it on the host
        Entity hostPlayer = FindScenePlayer(hostWorld);
        double scenePlayerX = hostWorld.GetComponent<TransformComponent>(hostPlayer).Position.X;
        Assert.Equal(0.0, scenePlayerX, 3);

        // ownership handover: the client leaves and its player is destroyed on the host
        Entity hostPuppet = FindSpawnedPuppet(hostWorld);
        client.Dispose();
        PumpHost(host, () => !hostWorld.Entities.Contains(hostPuppet), frames: 400);
        Assert.DoesNotContain(hostPuppet, hostWorld.Entities);
    }

    [Fact]
    public void OverFastOwnerUpdateIsClampedAndTheClientIsCorrected()
    {
        using TempAssetProject project = new();
        project.WriteAsset("scripts/mover.luau", MoverScript);
        AssetDatabase assets = new(project.RootPath);
        assets.Refresh();
        Assert.True(assets.TryGetId("assets/scripts/mover.luau", out AssetId scriptId));

        SceneDocument document = BuildOwnerScene(scriptId.ToString());
        NetworkPlayerTemplate template = NetworkPlayerTemplate.Extract(document)!;
        JoinCode joinCode = JoinCode.Generate();
        EcsWorld hostWorld = SceneWorldFactory.CreateWorld(document);
        EcsWorld clientWorld = SceneWorldFactory.CreateWorld(document);
        using PlaySession host = new(
            hostWorld, assets, AudioOutput.Silent, _ => { },
            NetworkPlayOptions.Host(0, joinCode, template));
        host.Start();
        using PlaySession client = new(
            clientWorld, assets, AudioOutput.Silent, _ => { },
            NetworkPlayOptions.Client("127.0.0.1", host.HostPort!.Value, joinCode, template));
        client.Start();

        PumpBoth(host, client, () =>
            client.ClientReplication?.OwnedNetworkId != null && host.HostPeerCount == 1);
        Entity clientOwned = FindOwnedEntity(clientWorld, client.ClientReplication!.LocalPeerId!.Value);

        // teleport far beyond what MaxOwnerSpeed allows in one step: the host clamps the update
        TransformComponent clientTransform = clientWorld.GetComponent<TransformComponent>(clientOwned);
        clientTransform.Position = new Vector3(50.0, 0.0, 2.0);
        PumpBoth(host, client, 60);

        // the correction teleports the client back near the allowed travel, nowhere near x 50
        double correctedX = clientWorld.GetComponent<TransformComponent>(clientOwned).Position.X;
        Assert.True(correctedX < 10.0, "client was corrected back, x " + correctedX);
        double hostX = hostWorld.GetComponent<TransformComponent>(FindSpawnedPuppet(hostWorld)).Position.X;
        Assert.True(hostX < 10.0, "host clamped the teleport, x " + hostX);

        client.Dispose();
    }

    [Fact]
    public void OwnerAuthorityRoundTripsThroughSceneSerialization()
    {
        SceneDocument document = new();
        SceneObject sceneObject = document.CreateObject("Puppet");
        sceneObject.AddComponent(new TransformComponent());
        sceneObject.AddComponent(new NetworkReplicationComponent
        {
            Authority = NetworkAuthority.Owner,
            MaxOwnerSpeed = 7.5
        });

        SceneDocument roundTripped = SceneSerializer.Deserialize(SceneSerializer.Serialize(document));
        NetworkReplicationComponent replication = roundTripped.Objects[0].Components
            .OfType<NetworkReplicationComponent>()
            .Single();
        Assert.Equal(NetworkAuthority.Owner, replication.Authority);
        Assert.Equal(7.5, replication.MaxOwnerSpeed);
    }

    [Fact]
    public void AuthorityDefaultsAreHostAndTwentyWhenMissing()
    {
        SceneDocument document = new();
        SceneObject sceneObject = document.CreateObject("Puppet");
        sceneObject.AddComponent(new TransformComponent());
        sceneObject.AddComponent(new NetworkReplicationComponent());

        // the serializer writes defaults explicitly, so strip the fields to prove missing means default
        string json = SceneSerializer.Serialize(document)
            .Replace("\"authority\": \"host\",", "")
            .Replace("\"maxOwnerSpeed\": 20,", "")
            .Replace("\"maxOwnerSpeed\": 20.0,", "");
        Assert.DoesNotContain("authority", json);
        SceneDocument roundTripped = SceneSerializer.Deserialize(json);
        NetworkReplicationComponent replication = roundTripped.Objects[0].Components
            .OfType<NetworkReplicationComponent>()
            .Single();
        Assert.Equal(NetworkAuthority.Host, replication.Authority);
        Assert.Equal(20.0, replication.MaxOwnerSpeed);
    }

    [Fact]
    public void MaxOwnerSpeedMustBeFiniteAndPositive()
    {
        SceneDocument document = new();
        SceneObject sceneObject = document.CreateObject("Puppet");
        sceneObject.AddComponent(new TransformComponent());
        sceneObject.AddComponent(new NetworkReplicationComponent { MaxOwnerSpeed = 0.0 });
        Assert.Throws<SceneSerializationException>(() => SceneSerializer.Serialize(document));
    }

    private static SceneDocument BuildOwnerScene(string scriptAssetId)
    {
        SceneDocument document = new();
        SceneObject hostPlayer = document.CreateObject("Player");
        hostPlayer.AddComponent(new TransformComponent { Position = new Vector3(0.0, 0.0, 0.0) });
        hostPlayer.AddComponent(new ScriptComponent { ScriptAssetId = scriptAssetId });
        hostPlayer.AddComponent(new NetworkReplicationComponent());

        SceneObject template = document.CreateObject("Player 2");
        template.AddComponent(new TransformComponent { Position = new Vector3(0.0, 0.0, 2.0) });
        template.AddComponent(new ScriptComponent { ScriptAssetId = scriptAssetId });
        template.AddComponent(new NetworkReplicationComponent { Authority = NetworkAuthority.Owner });
        template.AddComponent(new NetworkPlayerComponent());
        return document;
    }

    private static Entity FindScenePlayer(EcsWorld world)
    {
        foreach ((Entity entity, NameComponent name) in world.Query<NameComponent>())
        {
            if (name.Value == "Player")
            {
                return entity;
            }
        }

        throw new InvalidOperationException("No scene Player in this world.");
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

        throw new InvalidOperationException("No entity owned by peer " + peerId + ".");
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

    private static void PumpBoth(PlaySession host, PlaySession client, int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            host.Tick(FrameSeconds);
            client.Tick(FrameSeconds);
            Thread.Sleep(4);
        }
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
