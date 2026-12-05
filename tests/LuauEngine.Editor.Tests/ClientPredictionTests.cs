using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class ClientPredictionTests
{
    [Fact]
    public void SendInputWithoutPredictionDoesNotMoveOwnedEntity()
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
            0,
            "disabled-prediction-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            host.Port,
            "disabled-prediction-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => client.IsConnected && host.PeerIds.Count == 1 && replicationClient.IsSessionReady);

        replicationClient.SendInput(new Vector3(1.0, 0.0, 0.0));

        var transform = GetSingleTransform(clientWorld);
        Assert.Equal(0.0, transform.Position.X, precision: 5);
    }

    [Fact]
    public void SendInputWithPredictionMovesOwnedEntityImmediately()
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
            0,
            "immediate-prediction-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            host.Port,
            "immediate-prediction-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => client.IsConnected && host.PeerIds.Count == 1 && replicationClient.IsSessionReady);
        replicationClient.EnablePrediction(ClientPredictionTestHelpers.CreateMovementCallback(clientWorld));

        replicationClient.SendInput(new Vector3(1.0, 0.0, 0.0));

        var transform = GetSingleTransform(clientWorld);
        Assert.Equal(0.5, transform.Position.X, precision: 5);
    }

    [Fact]
    public void CorrectPredictionReplaysPendingInputsWithoutCorrectionEvent()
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
            0,
            "correct-prediction-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            host.Port,
            "correct-prediction-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => client.IsConnected && host.PeerIds.Count == 1 && replicationClient.IsSessionReady);
        replicationClient.EnablePrediction(ClientPredictionTestHelpers.CreateMovementCallback(clientWorld));
        var correctionCount = 0;
        replicationClient.PredictionCorrected += _ => correctionCount++;

        for (var index = 0; index < 3; index++)
        {
            replicationClient.SendInput(new Vector3(1.0, 0.0, 0.0));
            NetworkTestHelpers.PumpFor(host, client, 5);
        }

        Assert.Equal(1.5, GetSingleTransform(clientWorld).Position.X, precision: 5);
        replicationHost.ApplyQueuedInputs(
            hostWorld,
            ClientPredictionTestHelpers.CreateMovementCallback(hostWorld));
        replicationHost.SendSnapshot(hostWorld, 1);

        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => replicationClient.LatestTick == 1 && replicationClient.PendingInputs.Count == 2);

        Assert.Equal(0.5, GetSingleTransform(hostWorld).Position.X, precision: 5);
        Assert.Equal(1.5, GetSingleTransform(clientWorld).Position.X, precision: 5);
        Assert.Equal(0.0, replicationClient.LastPredictionError, precision: 8);
        Assert.Equal(0, correctionCount);
        Assert.Equal(2, replicationClient.PendingInputs.Count);
    }

    [Fact]
    public void MispredictionCorrectsToHostStateAndReplaysRemainingInputs()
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
            0,
            "misprediction-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            host.Port,
            "misprediction-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => client.IsConnected && host.PeerIds.Count == 1 && replicationClient.IsSessionReady);
        replicationClient.EnablePrediction(ClientPredictionTestHelpers.CreateMovementCallback(clientWorld));
        var correctionCount = 0;
        replicationClient.PredictionCorrected += _ => correctionCount++;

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

        Assert.Equal(0.25, GetSingleTransform(hostWorld).Position.X, precision: 5);
        Assert.Equal(1.25, GetSingleTransform(clientWorld).Position.X, precision: 5);
        Assert.True(replicationClient.LastPredictionError > 0.1);
        Assert.Equal(1, correctionCount);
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

