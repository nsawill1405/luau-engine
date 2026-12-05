using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class InterpolationReplicationTests
{
    private const int InterpolatedRemotePort = 38220;
    private const int DisabledInterpolationPort = 38221;

    [Fact]
    public void RemoteClientInterpolatesWhilePredictedOwnerKeepsPredictedTransform()
    {
        var scene = CreateOwnedScene();
        var hostWorld = SceneWorldFactory.CreateWorld(scene);
        var ownerWorld = SceneWorldFactory.CreateWorld(scene);
        var remoteWorld = SceneWorldFactory.CreateWorld(scene);
        using var host = new NetworkHost();
        using var ownerClient = new NetworkClient();
        using var remoteClient = new NetworkClient();
        var replicationHost = new TransformReplicationHost(host);
        var ownerReplicationClient = new TransformReplicationClient(ownerClient);
        var remoteReplicationClient = new TransformReplicationClient(remoteClient);
        ownerReplicationClient.AttachWorld(ownerWorld);
        remoteReplicationClient.AttachWorld(remoteWorld);
        replicationHost.BindScene(hostWorld);
        ownerReplicationClient.EnablePrediction(
            ClientPredictionTestHelpers.CreateMovementCallback(ownerWorld));
        ownerReplicationClient.EnableInterpolation(new InterpolationSettings(DelayTicks: 1));
        remoteReplicationClient.EnableInterpolation(new InterpolationSettings(DelayTicks: 1));
        host.Start(
            InterpolatedRemotePort,
            "interpolated-remote-test",
            TransformReplicationMessages.ProtocolVersion);
        ownerClient.Connect(
            "127.0.0.1",
            InterpolatedRemotePort,
            "interpolated-remote-test",
            TransformReplicationMessages.ProtocolVersion);
        remoteClient.Connect(
            "127.0.0.1",
            InterpolatedRemotePort,
            "interpolated-remote-test",
            TransformReplicationMessages.ProtocolVersion);
        var clients = new[] { ownerClient, remoteClient };
        NetworkTestHelpers.PumpUntil(
            host,
            clients,
            () => ownerClient.IsConnected &&
                remoteClient.IsConnected &&
                host.PeerIds.Count == 2 &&
                ownerReplicationClient.OwnedNetworkId != null &&
                remoteReplicationClient.LocalPeerId != null);

        replicationHost.SendSnapshot(hostWorld, 1);
        NetworkTestHelpers.PumpUntil(
            host,
            clients,
            () => ownerReplicationClient.LatestTick == 1 && remoteReplicationClient.LatestTick == 1);
        Assert.Equal(0.0, GetSingleTransform(remoteWorld).Position.X, precision: 5);

        ownerReplicationClient.SendInput(new Vector3(1.0, 0.0, 0.0));
        var hostTransform = GetSingleTransform(hostWorld);
        hostTransform.Position = new Vector3(4.0, 0.0, 0.0);
        replicationHost.SendSnapshot(hostWorld, 2);
        NetworkTestHelpers.PumpUntil(
            host,
            clients,
            () => ownerReplicationClient.LatestTick == 2 && remoteReplicationClient.LatestTick == 2);

        Assert.Equal(0.0, GetSingleTransform(remoteWorld).Position.X, precision: 5);
        Assert.Equal(4.5, GetSingleTransform(ownerWorld).Position.X, precision: 5);

        remoteReplicationClient.AdvanceInterpolation(1.5);
        ownerReplicationClient.AdvanceInterpolation(1.5);

        Assert.Equal(2.0, GetSingleTransform(remoteWorld).Position.X, precision: 5);
        Assert.Equal(4.5, GetSingleTransform(ownerWorld).Position.X, precision: 5);
    }

    [Fact]
    public void SnapshotSnapsImmediatelyWithoutInterpolation()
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
            DisabledInterpolationPort,
            "disabled-interpolation-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            DisabledInterpolationPort,
            "disabled-interpolation-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => client.IsConnected && host.PeerIds.Count == 1 && replicationClient.OwnedNetworkId != null);
        replicationHost.SendSnapshot(hostWorld, 1);
        NetworkTestHelpers.PumpUntil(host, client, () => replicationClient.LatestTick == 1);

        GetSingleTransform(hostWorld).Position = new Vector3(4.0, 0.0, 0.0);
        replicationHost.SendSnapshot(hostWorld, 2);

        NetworkTestHelpers.PumpUntil(host, client, () => replicationClient.LatestTick == 2);
        Assert.Equal(4.0, GetSingleTransform(clientWorld).Position.X, precision: 5);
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
