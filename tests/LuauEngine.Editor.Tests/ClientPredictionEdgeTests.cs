using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class ClientPredictionEdgeTests
{
    private const int RemoteEntityPort = 38214;
    private const int MissingOwnedEntryPort = 38215;
    private const int DisconnectResetPort = 38216;

    [Fact]
    public void RemoteEntityStillSnapsToSnapshotValues()
    {
        var scene = CreateOwnedScene();
        var hostWorld = SceneWorldFactory.CreateWorld(scene);
        var firstClientWorld = SceneWorldFactory.CreateWorld(scene);
        var secondClientWorld = SceneWorldFactory.CreateWorld(scene);
        using var host = new NetworkHost();
        using var firstClient = new NetworkClient();
        using var secondClient = new NetworkClient();
        var replicationHost = new TransformReplicationHost(host);
        var firstReplicationClient = new TransformReplicationClient(firstClient);
        var secondReplicationClient = new TransformReplicationClient(secondClient);
        firstReplicationClient.AttachWorld(firstClientWorld);
        secondReplicationClient.AttachWorld(secondClientWorld);
        replicationHost.BindScene(hostWorld);
        host.Start(
            RemoteEntityPort,
            "remote-prediction-test",
            TransformReplicationMessages.ProtocolVersion);
        firstClient.Connect(
            "127.0.0.1",
            RemoteEntityPort,
            "remote-prediction-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(
            host,
            firstClient,
            () => firstClient.IsConnected &&
                host.PeerIds.Count == 1 &&
                firstReplicationClient.OwnedNetworkId != null);
        secondClient.Connect(
            "127.0.0.1",
            RemoteEntityPort,
            "remote-prediction-test",
            TransformReplicationMessages.ProtocolVersion);
        var clients = new[] { firstClient, secondClient };
        NetworkTestHelpers.PumpUntil(
            host,
            clients,
            () => firstClient.IsConnected &&
                secondClient.IsConnected &&
                host.PeerIds.Count == 2 &&
                secondReplicationClient.LocalPeerId != null);
        Assert.Null(secondReplicationClient.OwnedNetworkId);
        secondReplicationClient.EnablePrediction(
            ClientPredictionTestHelpers.CreateMovementCallback(secondClientWorld));
        var remoteTransform = GetSingleTransform(secondClientWorld);
        remoteTransform.Position = new Vector3(9.0, 0.0, 0.0);

        firstReplicationClient.SendInput(new Vector3(1.0, 0.0, 0.0));
        NetworkTestHelpers.PumpFor(host, firstClient, 20);
        replicationHost.ApplyQueuedInputs(
            hostWorld,
            ClientPredictionTestHelpers.CreateMovementCallback(hostWorld));
        replicationHost.SendSnapshot(hostWorld, 1);

        NetworkTestHelpers.PumpUntil(
            host,
            clients,
            () => secondReplicationClient.LatestTick == 1);
        Assert.Equal(0.5, remoteTransform.Position.X, precision: 5);
    }

    [Fact]
    public void SnapshotWithoutOwnedEntryLeavesPredictedTransformAlone()
    {
        var scene = CreateOwnedScene();
        var hostWorld = SceneWorldFactory.CreateWorld(scene);
        var clientWorld = SceneWorldFactory.CreateWorld(scene);
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationHost = new TransformReplicationHost(
            host,
            new NetworkSpawnRegistry(),
            new SnapshotSettings(RedundantSnapshots: 1));
        var replicationClient = new TransformReplicationClient(client);
        replicationClient.AttachWorld(clientWorld);
        replicationHost.BindScene(hostWorld);
        host.Start(
            MissingOwnedEntryPort,
            "missing-owned-entry-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            MissingOwnedEntryPort,
            "missing-owned-entry-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => client.IsConnected && host.PeerIds.Count == 1 && replicationClient.OwnedNetworkId != null);
        replicationClient.EnablePrediction(ClientPredictionTestHelpers.CreateMovementCallback(clientWorld));
        replicationHost.SendSnapshot(hostWorld, 1);
        NetworkTestHelpers.PumpUntil(host, client, () => replicationClient.LatestTick == 1);

        replicationClient.SendInput(new Vector3(1.0, 0.0, 0.0));
        NetworkTestHelpers.PumpFor(host, client, 20);
        replicationHost.SendSnapshot(hostWorld, 2);

        Assert.Equal(0, replicationHost.LastSnapshotStats.EntityCount);
        NetworkTestHelpers.PumpUntil(host, client, () => replicationClient.LatestTick == 2);
        Assert.Equal(0.5, GetSingleTransform(clientWorld).Position.X, precision: 5);
        Assert.Equal(0.0, replicationClient.LastPredictionError, precision: 8);
    }

    [Fact]
    public void DisconnectResetsLastPredictionError()
    {
        var scene = CreateOwnedScene();
        var hostWorld = SceneWorldFactory.CreateWorld(scene);
        var clientWorld = SceneWorldFactory.CreateWorld(scene);
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationHost = new TransformReplicationHost(host);
        var replicationClient = new TransformReplicationClient(client);
        replicationClient.AttachWorld(clientWorld);
        replicationHost.BindScene(hostWorld);
        host.Start(
            DisconnectResetPort,
            "disconnect-prediction-reset-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            DisconnectResetPort,
            "disconnect-prediction-reset-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => client.IsConnected && host.PeerIds.Count == 1 && replicationClient.OwnedNetworkId != null);
        replicationClient.EnablePrediction(ClientPredictionTestHelpers.CreateMovementCallback(clientWorld));
        for (var index = 0; index < 3; index++)
        {
            replicationClient.SendInput(new Vector3(1.0, 0.0, 0.0));
            NetworkTestHelpers.PumpFor(host, client, 5);
        }

        replicationHost.ApplyQueuedInputs(
            hostWorld,
            ClientPredictionTestHelpers.CreateClampedMovementCallback(hostWorld));
        replicationHost.SendSnapshot(hostWorld, 1);
        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => replicationClient.LatestTick == 1 && replicationClient.PendingInputs.Count == 2);
        Assert.True(replicationClient.LastPredictionError > 0.1);

        client.Stop();

        Assert.Equal(0.0, replicationClient.LastPredictionError, precision: 8);
    }

    private static SceneDocument CreateOwnedScene()
    {
        var scene = new SceneDocument();
        var sceneObject = scene.CreateObject("Owned");
        sceneObject.AddComponent(new TransformComponent());
        sceneObject.AddComponent(new NetworkReplicationComponent
        {
            ReplicateTransform = true,
            AssignToJoiningPeer = true
        });
        return scene;
    }

    private static TransformComponent GetSingleTransform(EcsWorld world)
    {
        var entity = world.Query<NetworkIdentityComponent>().Single().Entity;
        return world.GetComponent<TransformComponent>(entity);
    }
}
