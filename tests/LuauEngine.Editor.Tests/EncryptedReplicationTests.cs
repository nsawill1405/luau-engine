using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class EncryptedReplicationTests
{
    private const int FullSessionPort = 38411;
    private const int LargeSnapshotPort = 38412;
    private const string SessionKey = "encrypted-replication-test";

    [Fact]
    public void FullReplicationSessionWorksEncrypted()
    {
        var settings = EncryptedSessionTests.EncryptedSettings(JoinCode.Generate());
        var hostWorld = SceneWorldFactory.CreateWorld(new SceneDocument());
        var clientWorld = SceneWorldFactory.CreateWorld(new SceneDocument());
        using var host = new NetworkHost(settings);
        using var client = new NetworkClient(settings);
        var replicationHost = new TransformReplicationHost(host, CreateAvatarRegistry());
        var replicationClient = new TransformReplicationClient(client, CreateAvatarRegistry());
        replicationClient.AttachWorld(clientWorld);
        replicationHost.BindScene(hostWorld);
        host.Start(FullSessionPort, SessionKey, TransformReplicationMessages.ProtocolVersion);
        client.Connect("127.0.0.1", FullSessionPort, SessionKey, TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => replicationClient.IsSessionReady);
        var hostPeerId = host.PeerIds.Single();
        Entity? clientEntity = null;
        replicationClient.EntitySpawned += (entity, _) => clientEntity = entity;

        var hostEntity = replicationHost.Spawn("avatar", Vector3.Zero, Vector3.Zero, hostPeerId);
        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => clientEntity != null && replicationClient.OwnedNetworkId != null);
        replicationClient.EnablePrediction(ClientPredictionTestHelpers.CreateMovementCallback(clientWorld));
        for (var index = 0; index < 3; index++)
        {
            replicationClient.SendInput(new Vector3(1.0, 0.0, 0.0));
            NetworkTestHelpers.PumpFor(host, client, 5);
        }

        replicationHost.ApplyQueuedInputs(hostWorld, ClientPredictionTestHelpers.CreateMovementCallback(hostWorld));
        replicationHost.SendSnapshot(hostWorld, 1);
        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => replicationClient.LatestTick == 1 && replicationClient.PendingInputs.Count == 2);

        Assert.Equal(0.5, hostWorld.GetComponent<TransformComponent>(hostEntity).Position.X, precision: 5);
        Assert.Equal(1.5, clientWorld.GetComponent<TransformComponent>(clientEntity!.Value).Position.X, precision: 5);
        Assert.Equal(1u, replicationClient.LastAcknowledgedInput);
        Assert.Equal(1u, replicationHost.GetLastProcessedInput(hostPeerId));
        Assert.Equal(0.0, replicationClient.LastPredictionError, precision: 8);
        Assert.True(client.IsEncrypted);
    }

    [Fact]
    public void LargeSnapshotSplitsBelowTheEncryptedPacketLimit()
    {
        const int entityCount = 200;
        var scene = new SceneDocument();
        for (var index = 0; index < entityCount; index++)
        {
            var sceneObject = scene.CreateObject($"Replicated{index}");
            sceneObject.AddComponent(new TransformComponent());
            sceneObject.AddComponent(new NetworkReplicationComponent());
        }

        var settings = EncryptedSessionTests.EncryptedSettings(JoinCode.Generate());
        var hostWorld = SceneWorldFactory.CreateWorld(scene);
        var clientWorld = SceneWorldFactory.CreateWorld(scene);
        using var host = new NetworkHost(settings);
        using var client = new NetworkClient(settings);
        var replicationHost = new TransformReplicationHost(host);
        var replicationClient = new TransformReplicationClient(client);
        replicationClient.AttachWorld(clientWorld);
        replicationHost.BindScene(hostWorld);
        host.Start(LargeSnapshotPort, SessionKey, TransformReplicationMessages.ProtocolVersion);
        client.Connect("127.0.0.1", LargeSnapshotPort, SessionKey, TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => clientWorld.Query<NetworkIdentityComponent>().Count() == entityCount);

        var position = 1.0;
        foreach (var (_, transform) in hostWorld.Query<TransformComponent>())
        {
            transform.Position = new Vector3(position, 0.0, 0.0);
            position += 1.0;
        }

        replicationHost.SendSnapshot(hostWorld, 1);
        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => clientWorld.Query<TransformComponent>()
                .Count(entry => entry.Component.Position.X != 0.0) == entityCount);

        Assert.True(replicationHost.LastSnapshotStats.PacketCount > 1);
        Assert.True(client.IsConnected);
    }

    private static NetworkSpawnRegistry CreateAvatarRegistry()
    {
        var registry = new NetworkSpawnRegistry();
        registry.Register("avatar", new EngineComponent[]
        {
            new TransformComponent(),
            new NetworkReplicationComponent
            {
                ReplicateTransform = true
            }
        });
        return registry;
    }
}
