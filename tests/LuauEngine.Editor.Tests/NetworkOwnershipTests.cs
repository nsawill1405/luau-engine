using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class NetworkOwnershipTests
{
    private const int OwnershipInputPort = 38119;
    private const int DisconnectPort = 38120;
    private const int LateAttachPort = 38121;
    private const int RejectedInputPort = 38122;
    private const int ReceivePumpIterations = 20;

    [Fact]
    public void JoiningClientOwnsEntityAndInputsApplyOnlyThroughFixedStep()
    {
        var scene = new SceneDocument();
        CreateReplicatedObject(scene, "FirstOwned", assignToJoiningPeer: true);
        CreateReplicatedObject(scene, "SecondOwned", assignToJoiningPeer: true);
        CreateReplicatedObject(scene, "NotAssignable", assignToJoiningPeer: false);
        var hostWorld = SceneWorldFactory.CreateWorld(scene);
        var clientWorld = SceneWorldFactory.CreateWorld(scene);

        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationHost = new TransformReplicationHost(host);
        var replicationClient = new TransformReplicationClient(client);
        replicationClient.AttachWorld(clientWorld);
        replicationHost.BindScene(hostWorld);
        host.Start(
            OwnershipInputPort,
            "ownership-input-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            OwnershipInputPort,
            "ownership-input-test",
            TransformReplicationMessages.ProtocolVersion);

        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => replicationClient.LocalPeerId != null && replicationClient.OwnedNetworkId != null);

        var hostPeerId = host.PeerIds.Single();
        Assert.Equal(hostPeerId, replicationClient.LocalPeerId);
        var ownership = hostWorld.Query<NetworkIdentityComponent>()
            .Single(entry => entry.Component.OwnerPeerId == hostPeerId);
        Assert.Equal(replicationClient.OwnedNetworkId, ownership.Component.NetworkId.Value);
        Assert.Single(
            hostWorld.Query<NetworkIdentityComponent>(),
            entry => entry.Component.OwnerPeerId != null);

        var initialPositions = CapturePositions(hostWorld);
        replicationClient.SendInput(new Vector3(1.0, 0.0, 0.0));
        NetworkTestHelpers.PumpFor(host, client, ReceivePumpIterations);
        AssertPositionsUnchanged(hostWorld, initialPositions);

        var applied = false;
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (!applied && DateTime.UtcNow < deadline)
        {
            host.Poll();
            client.Poll();
            replicationHost.ApplyQueuedInputs(hostWorld, (entity, command) =>
            {
                var transform = hostWorld.GetComponent<TransformComponent>(entity);
                transform.Position = Add(transform.Position, command.Movement);
                applied = true;
            });
            Thread.Sleep(5);
        }

        Assert.True(applied, "Timed out waiting for queued input.");
        foreach (var (entity, transform) in hostWorld.Query<TransformComponent>())
        {
            if (entity == ownership.Entity)
            {
                Assert.Equal(1.0, transform.Position.X, precision: 5);
            }
            else
            {
                Assert.Equal(initialPositions[entity], transform.Position);
            }
        }

        var callbackInvoked = false;
        replicationHost.ApplyQueuedInputs(hostWorld, (_, _) => callbackInvoked = true);
        Assert.False(callbackInvoked);
    }

    [Fact]
    public void HostReassignsOwnedEntityWhenOwnerDisconnects()
    {
        var scene = new SceneDocument();
        CreateReplicatedObject(scene, "Owned", assignToJoiningPeer: true);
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
            DisconnectPort,
            "ownership-disconnect-test",
            TransformReplicationMessages.ProtocolVersion);
        firstClient.Connect(
            "127.0.0.1",
            DisconnectPort,
            "ownership-disconnect-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(
            host,
            firstClient,
            () => firstReplicationClient.OwnedNetworkId != null);
        var ownedNetworkId = firstReplicationClient.OwnedNetworkId!.Value;

        secondClient.Connect(
            "127.0.0.1",
            DisconnectPort,
            "ownership-disconnect-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(
            host,
            new[] { firstClient, secondClient },
            () => secondReplicationClient.LocalPeerId != null);
        Assert.Null(secondReplicationClient.OwnedNetworkId);

        firstClient.Stop();
        Assert.Null(firstReplicationClient.LocalPeerId);
        Assert.Null(firstReplicationClient.OwnedNetworkId);
        NetworkTestHelpers.PumpUntil(
            host,
            secondClient,
            () => secondReplicationClient.OwnedNetworkId == ownedNetworkId);

        var secondPeerId = secondReplicationClient.LocalPeerId!.Value;
        var identity = hostWorld.Query<NetworkIdentityComponent>().Single().Component;
        Assert.Equal(secondPeerId, identity.OwnerPeerId);
    }

    [Fact]
    public void ClientAttachingWorldAfterBindingsStillBindsEntities()
    {
        var scene = new SceneDocument();
        CreateReplicatedObject(scene, "Owned", assignToJoiningPeer: true);
        var hostWorld = SceneWorldFactory.CreateWorld(scene);
        var clientWorld = SceneWorldFactory.CreateWorld(scene);

        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationHost = new TransformReplicationHost(host);
        var replicationClient = new TransformReplicationClient(client);
        replicationHost.BindScene(hostWorld);
        host.Start(
            LateAttachPort,
            "late-attach-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            LateAttachPort,
            "late-attach-test",
            TransformReplicationMessages.ProtocolVersion);

        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => replicationClient.OwnedNetworkId != null);
        replicationClient.AttachWorld(clientWorld);

        var identity = clientWorld.Query<NetworkIdentityComponent>().Single().Component;
        Assert.Equal(replicationClient.OwnedNetworkId!.Value, identity.NetworkId.Value);
        Assert.Equal(replicationClient.LocalPeerId, identity.OwnerPeerId);
    }

    [Fact]
    public void HostCountsMalformedInputWithoutCrashing()
    {
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationHost = new TransformReplicationHost(host);
        host.Start(
            RejectedInputPort,
            "rejected-input-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            RejectedInputPort,
            "rejected-input-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => client.IsConnected && host.PeerIds.Count == 1);
        var malformedPayload = new byte[]
        {
            TransformReplicationMessages.InputCommandType,
            TransformReplicationMessages.ProtocolVersion
        };

        client.SendSequenced(malformedPayload);

        NetworkTestHelpers.PumpUntil(host, client, () => replicationHost.RejectedInputCount == 1);
        Assert.Equal(1, replicationHost.RejectedInputCount);
    }

    private static void CreateReplicatedObject(
        SceneDocument scene,
        string name,
        bool assignToJoiningPeer)
    {
        var sceneObject = scene.CreateObject(name);
        sceneObject.AddComponent(new TransformComponent());
        sceneObject.AddComponent(new NetworkReplicationComponent
        {
            ReplicateTransform = true,
            AssignToJoiningPeer = assignToJoiningPeer
        });
    }

    private static Dictionary<Entity, Vector3> CapturePositions(EcsWorld world)
    {
        var positions = new Dictionary<Entity, Vector3>();
        foreach (var (entity, transform) in world.Query<TransformComponent>())
        {
            positions[entity] = transform.Position;
        }

        return positions;
    }

    private static void AssertPositionsUnchanged(
        EcsWorld world,
        IReadOnlyDictionary<Entity, Vector3> initialPositions)
    {
        foreach (var (entity, transform) in world.Query<TransformComponent>())
        {
            Assert.Equal(initialPositions[entity], transform.Position);
        }
    }

    private static Vector3 Add(Vector3 position, Vector3 movement)
    {
        return new Vector3(
            position.X + movement.X,
            position.Y + movement.Y,
            position.Z + movement.Z);
    }
}
