using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SpawnReplicationTests
{
    private const int SpawnMoveDestroyPort = 38123;
    private const int LateJoinerPort = 38124;
    private const int DestroyReassignmentPort = 38125;
    private const int AssignableSpawnPort = 38126;
    private const int ClientStopPort = 38127;

    [Fact]
    public void SpawnedEntityReplicatesMovesAndDestroysOnClient()
    {
        var hostWorld = CreateEmptyWorld();
        var clientWorld = CreateEmptyWorld();
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationHost = new TransformReplicationHost(host, CreateAvatarRegistry());
        var replicationClient = new TransformReplicationClient(client, CreateAvatarRegistry());
        replicationClient.AttachWorld(clientWorld);
        replicationHost.BindScene(hostWorld);
        host.Start(
            SpawnMoveDestroyPort,
            "spawn-replication-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            SpawnMoveDestroyPort,
            "spawn-replication-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => replicationClient.LocalPeerId != null);
        var hostPeerId = host.PeerIds.Single();
        Entity? clientSpawnedEntity = null;
        uint? spawnedEventNetworkId = null;
        uint? destroyedEventNetworkId = null;
        replicationClient.EntitySpawned += (entity, networkId) =>
        {
            clientSpawnedEntity = entity;
            spawnedEventNetworkId = networkId;
        };
        replicationClient.EntityDestroyed += networkId => destroyedEventNetworkId = networkId;

        var hostEntity = replicationHost.Spawn(
            "avatar",
            new Vector3(1.0, 2.0, 3.0),
            new Vector3(10.0, 20.0, 30.0),
            hostPeerId);
        var networkId = hostWorld.GetComponent<NetworkIdentityComponent>(hostEntity).NetworkId.Value;
        NetworkTestHelpers.PumpUntil(host, client, () => clientSpawnedEntity != null);

        var clientEntity = clientSpawnedEntity!.Value;
        Assert.Equal(networkId, spawnedEventNetworkId);
        Assert.Equal(networkId, replicationClient.OwnedNetworkId);
        var clientTransform = clientWorld.GetComponent<TransformComponent>(clientEntity);
        Assert.Equal(3.0, clientTransform.Position.Z, precision: 5);
        Assert.Equal(20.0, clientTransform.RotationDegrees.Y, precision: 5);
        Assert.Equal(Vector3.One, clientTransform.Scale);
        var clientIdentity = clientWorld.GetComponent<NetworkIdentityComponent>(clientEntity);
        Assert.Equal(hostPeerId, clientIdentity.OwnerPeerId);

        var hostTransform = hostWorld.GetComponent<TransformComponent>(hostEntity);
        hostTransform.Position = new Vector3(4.0, 5.0, 6.0);
        hostTransform.RotationDegrees = new Vector3(40.0, 50.0, 60.0);
        replicationHost.SendSnapshot(hostWorld, 1);
        NetworkTestHelpers.PumpUntil(host, client, () => replicationClient.LatestTick == 1);

        Assert.Equal(6.0, clientTransform.Position.Z, precision: 5);
        Assert.Equal(60.0, clientTransform.RotationDegrees.Z, precision: 5);

        replicationHost.Destroy(hostEntity);
        NetworkTestHelpers.PumpUntil(host, client, () => destroyedEventNetworkId == networkId);

        Assert.DoesNotContain(clientEntity, clientWorld.Entities);
        Assert.Empty(clientWorld.Query<NetworkSpawnComponent>());
    }

    [Fact]
    public void LateJoinerReceivesCurrentManifestWithoutDestroyedEntities()
    {
        var scene = new SceneDocument();
        var keptSceneObject = CreateReplicatedObject(scene, "Kept", assignToJoiningPeer: false);
        var destroyedSceneObject = CreateReplicatedObject(scene, "Destroyed", assignToJoiningPeer: false);
        var hostWorld = SceneWorldFactory.CreateWorld(scene);
        var clientWorld = SceneWorldFactory.CreateWorld(scene);
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationHost = new TransformReplicationHost(host, CreateAvatarRegistry());
        var replicationClient = new TransformReplicationClient(client, CreateAvatarRegistry());
        replicationClient.AttachWorld(clientWorld);
        replicationHost.BindScene(hostWorld);
        var hostSceneEntities = hostWorld.Query<SceneObjectReferenceComponent>()
            .ToDictionary(entry => entry.Component.SceneObjectId, entry => entry.Entity);
        var keptSpawn = replicationHost.Spawn("avatar", Vector3.Zero, Vector3.Zero);
        var destroyedSpawn = replicationHost.Spawn("avatar", Vector3.Zero, Vector3.Zero);
        var keptTransform = hostWorld.GetComponent<TransformComponent>(keptSpawn);
        keptTransform.Position = new Vector3(7.0, 8.0, 9.0);
        replicationHost.Destroy(hostSceneEntities[destroyedSceneObject.Id]);
        replicationHost.Destroy(destroyedSpawn);
        host.Start(
            LateJoinerPort,
            "spawn-late-join-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            LateJoinerPort,
            "spawn-late-join-test",
            TransformReplicationMessages.ProtocolVersion);

        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => clientWorld.Query<NetworkSpawnComponent>().Any());

        Assert.Equal(2, clientWorld.Entities.Count);
        var sceneReference = Assert.Single(clientWorld.Query<SceneObjectReferenceComponent>());
        Assert.Equal(keptSceneObject.Id, sceneReference.Component.SceneObjectId);
        var spawnedEntry = Assert.Single(clientWorld.Query<NetworkSpawnComponent>());
        var spawnedTransform = clientWorld.GetComponent<TransformComponent>(spawnedEntry.Entity);
        Assert.Equal(7.0, spawnedTransform.Position.X, precision: 5);
        Assert.Equal(8.0, spawnedTransform.Position.Y, precision: 5);
        Assert.Equal(9.0, spawnedTransform.Position.Z, precision: 5);
        Assert.True(clientWorld.TryGetComponent(sceneReference.Entity, out NetworkIdentityComponent? _));
    }

    [Fact]
    public void DestroyingOwnedEntityReassignsPeerToAnotherAssignableEntity()
    {
        var scene = new SceneDocument();
        CreateReplicatedObject(scene, "First", assignToJoiningPeer: true);
        CreateReplicatedObject(scene, "Second", assignToJoiningPeer: true);
        var hostWorld = SceneWorldFactory.CreateWorld(scene);
        var clientWorld = SceneWorldFactory.CreateWorld(scene);
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationHost = new TransformReplicationHost(host);
        var replicationClient = new TransformReplicationClient(client);
        replicationClient.AttachWorld(clientWorld);
        replicationHost.BindScene(hostWorld);
        host.Start(
            DestroyReassignmentPort,
            "destroy-reassignment-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            DestroyReassignmentPort,
            "destroy-reassignment-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => replicationClient.OwnedNetworkId != null);
        var hostPeerId = host.PeerIds.Single();
        var originalNetworkId = replicationClient.OwnedNetworkId!.Value;
        var ownedEntity = hostWorld.Query<NetworkIdentityComponent>()
            .Single(entry => entry.Component.OwnerPeerId == hostPeerId)
            .Entity;

        replicationHost.Destroy(ownedEntity);

        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => replicationClient.OwnedNetworkId != null &&
                replicationClient.OwnedNetworkId != originalNetworkId);
        var newOwner = hostWorld.Query<NetworkIdentityComponent>()
            .Single(entry => entry.Component.OwnerPeerId == hostPeerId)
            .Component;
        Assert.Equal(replicationClient.OwnedNetworkId, newOwner.NetworkId.Value);
    }

    [Fact]
    public void SpawningAssignableTemplateAssignsItToPeerWithoutOwnership()
    {
        var hostWorld = CreateEmptyWorld();
        var clientWorld = CreateEmptyWorld();
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationHost = new TransformReplicationHost(host, CreateAvatarRegistry(assignToJoiningPeer: true));
        var replicationClient = new TransformReplicationClient(client, CreateAvatarRegistry(assignToJoiningPeer: true));
        replicationClient.AttachWorld(clientWorld);
        replicationHost.BindScene(hostWorld);
        host.Start(
            AssignableSpawnPort,
            "assignable-spawn-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            AssignableSpawnPort,
            "assignable-spawn-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => replicationClient.LocalPeerId != null);
        Assert.Null(replicationClient.OwnedNetworkId);

        var hostEntity = replicationHost.Spawn("avatar", Vector3.Zero, Vector3.Zero);
        var networkId = hostWorld.GetComponent<NetworkIdentityComponent>(hostEntity).NetworkId.Value;

        NetworkTestHelpers.PumpUntil(host, client, () => replicationClient.OwnedNetworkId == networkId);
        var hostPeerId = host.PeerIds.Single();
        Assert.Equal(hostPeerId, hostWorld.GetComponent<NetworkIdentityComponent>(hostEntity).OwnerPeerId);
    }

    [Fact]
    public void ClientStopDestroysSpawnedEntitiesLocally()
    {
        var hostWorld = CreateEmptyWorld();
        var clientWorld = CreateEmptyWorld();
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationHost = new TransformReplicationHost(host, CreateAvatarRegistry());
        var replicationClient = new TransformReplicationClient(client, CreateAvatarRegistry());
        replicationClient.AttachWorld(clientWorld);
        replicationHost.BindScene(hostWorld);
        host.Start(
            ClientStopPort,
            "client-stop-spawn-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            ClientStopPort,
            "client-stop-spawn-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => replicationClient.LocalPeerId != null);
        Entity? clientSpawnedEntity = null;
        uint? destroyedEventNetworkId = null;
        replicationClient.EntitySpawned += (entity, _) => clientSpawnedEntity = entity;
        replicationClient.EntityDestroyed += networkId => destroyedEventNetworkId = networkId;
        var hostEntity = replicationHost.Spawn("avatar", Vector3.Zero, Vector3.Zero);
        var networkId = hostWorld.GetComponent<NetworkIdentityComponent>(hostEntity).NetworkId.Value;
        NetworkTestHelpers.PumpUntil(host, client, () => clientSpawnedEntity != null);

        client.Stop();

        Assert.Equal(networkId, destroyedEventNetworkId);
        Assert.DoesNotContain(clientSpawnedEntity!.Value, clientWorld.Entities);
        Assert.Empty(clientWorld.Query<NetworkSpawnComponent>());
    }

    private static EcsWorld CreateEmptyWorld()
    {
        return SceneWorldFactory.CreateWorld(new SceneDocument());
    }

    private static SceneObject CreateReplicatedObject(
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
        return sceneObject;
    }

    private static NetworkSpawnRegistry CreateAvatarRegistry(bool assignToJoiningPeer = false)
    {
        var registry = new NetworkSpawnRegistry();
        registry.Register("avatar", new EngineComponent[]
        {
            new TransformComponent(),
            new NetworkReplicationComponent
            {
                ReplicateTransform = true,
                AssignToJoiningPeer = assignToJoiningPeer
            }
        });
        return registry;
    }
}
