using LuauEngine.Scene;

namespace LuauEngine.Networking;

public static class NetworkOwnership
{
    public static void AssignAvailableEntities(EcsWorld world, IEnumerable<int> peerIds)
    {
        AssignAvailableEntities(world, peerIds, new HashSet<uint>());
    }

    // reserved entities stay unowned and are never handed to a joining peer
    public static void AssignAvailableEntities(
        EcsWorld world,
        IEnumerable<int> peerIds,
        IReadOnlySet<uint> reservedNetworkIds)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(peerIds);
        ArgumentNullException.ThrowIfNull(reservedNetworkIds);
        foreach (var peerId in peerIds.OrderBy(peerId => peerId))
        {
            if (OwnsEntity(world, peerId))
            {
                continue;
            }

            var identity = FindUnownedAssignableIdentity(world, reservedNetworkIds);
            if (identity == null)
            {
                return;
            }

            identity.OwnerPeerId = peerId;
        }
    }

    public static void ReleasePeer(EcsWorld world, int peerId)
    {
        ArgumentNullException.ThrowIfNull(world);
        foreach (var (_, identity) in world.Query<NetworkIdentityComponent>())
        {
            if (identity.OwnerPeerId == peerId)
            {
                identity.OwnerPeerId = null;
            }
        }
    }

    private static bool OwnsEntity(EcsWorld world, int peerId)
    {
        foreach (var (_, identity) in world.Query<NetworkIdentityComponent>())
        {
            if (identity.OwnerPeerId == peerId)
            {
                return true;
            }
        }

        return false;
    }

    private static NetworkIdentityComponent? FindUnownedAssignableIdentity(
        EcsWorld world,
        IReadOnlySet<uint> reservedNetworkIds)
    {
        NetworkIdentityComponent? lowestIdentity = null;
        foreach (var (entity, identity) in world.Query<NetworkIdentityComponent>())
        {
            if (identity.OwnerPeerId != null ||
                reservedNetworkIds.Contains(identity.NetworkId.Value) ||
                !world.TryGetComponent(entity, out NetworkReplicationComponent? replication) ||
                !replication.AssignToJoiningPeer ||
                !replication.ReplicateTransform ||
                !world.TryGetComponent(entity, out TransformComponent? _))
            {
                continue;
            }

            if (lowestIdentity == null || identity.NetworkId.Value < lowestIdentity.NetworkId.Value)
            {
                lowestIdentity = identity;
            }
        }

        return lowestIdentity;
    }
}
