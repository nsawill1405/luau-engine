using LuauEngine.Scene;

namespace LuauEngine.Gameplay;

// the single definition of who simulates an owner-authoritative entity. the host simulates
// everything except entities a remote peer owns with Authority = Owner; the owning client
// simulates exactly those it owns. unowned and host-owned entities stay host-authoritative.
public static class NetworkAuthorityRules
{
    // host-side: a remote peer owns this entity with owner authority, so the host does not run
    // its scripts and treats it as kinematic in physics
    public static bool IsRemoteOwnerDriven(EcsWorld world, Entity entity)
    {
        if (!world.TryGetComponent(entity, out NetworkIdentityComponent? identity) || identity.OwnerPeerId is null)
        {
            return false;
        }

        return world.TryGetComponent(entity, out NetworkReplicationComponent? replication) &&
            replication.Authority == NetworkAuthority.Owner;
    }

    // client-side: this entity belongs to the local peer with owner authority, so the client
    // simulates it locally and ignores the host's snapshots for it
    public static bool IsLocallyOwnerDriven(EcsWorld world, Entity entity, int? localPeerId)
    {
        if (localPeerId is null)
        {
            return false;
        }

        if (!world.TryGetComponent(entity, out NetworkIdentityComponent? identity) || identity.OwnerPeerId != localPeerId.Value)
        {
            return false;
        }

        return world.TryGetComponent(entity, out NetworkReplicationComponent? replication) &&
            replication.Authority == NetworkAuthority.Owner;
    }
}
