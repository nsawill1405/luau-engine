using LuauEngine.Scene;

namespace LuauEngine.Networking;

// host side of owner-authoritative replication: owning clients stream the state of the entities
// they simulate, and the host validates the travel against a speed cap before accepting it.
// over-limit updates are clamped onto the movement direction and the owner is corrected;
// updates for entities the peer does not own, or that are not owner-authoritative, are ignored
public sealed partial class TransformReplicationHost
{
    private sealed class AcceptedOwnerState
    {
        public Vector3 Position;
        public uint HostTick;
    }

    private readonly Dictionary<uint, AcceptedOwnerState> _acceptedOwnerStates = new();
    private uint _hostTick;
    private double _fixedStepSeconds = 1.0 / 60.0;

    public int RejectedOwnerStates { get; private set; }

    // the gameplay layer knows the fixed step; the validator needs it to convert steps into seconds
    public void ConfigureOwnerValidation(double fixedStepSeconds)
    {
        if (!double.IsFinite(fixedStepSeconds) || fixedStepSeconds <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(fixedStepSeconds), "The fixed step must be finite and positive.");
        }

        _fixedStepSeconds = fixedStepSeconds;
    }

    private bool TryHandleOwnerStateMessage(int peerId, byte[] payload)
    {
        if (payload.Length == 0 || payload[0] != OwnerStateMessages.OwnerStateType)
        {
            return false;
        }

        OwnerState state = OwnerStateMessages.ReadOwnerState(payload);
        ProcessOwnerState(peerId, state);
        return true;
    }

    private void ProcessOwnerState(int peerId, OwnerState state)
    {
        if (_world is null)
        {
            return;
        }

        if (!OwnerStateValidator.IsFinite(state))
        {
            RejectedOwnerStates++;
            return;
        }

        Entity? entity = FindEntityByNetworkId(_world, state.NetworkId);
        if (entity is null)
        {
            RejectedOwnerStates++;
            return;
        }

        _world.TryGetComponent(entity.Value, out NetworkIdentityComponent? identity);
        _world.TryGetComponent(entity.Value, out NetworkReplicationComponent? replication);
        bool ownerAuthoritative = replication is not null && replication.Authority == NetworkAuthority.Owner;
        bool ownedByPeer = identity?.OwnerPeerId == peerId;
        if (!ownerAuthoritative || !ownedByPeer)
        {
            // unowned and host-owned entities are host-authoritative even with Authority = Owner,
            // so updates about them count as rejections too
            RejectedOwnerStates++;
            return;
        }

        var validator = new OwnerStateValidator(_fixedStepSeconds);
        Vector3 position = state.Position;
        bool clamped = false;
        if (_acceptedOwnerStates.TryGetValue(state.NetworkId, out AcceptedOwnerState? accepted))
        {
            int elapsedSteps = (int)Math.Min(int.MaxValue, _hostTick - accepted.HostTick);
            double allowed = validator.AllowedTravel(replication!.MaxOwnerSpeed, elapsedSteps);
            Vector3? clampedPosition = validator.ClampPosition(accepted.Position, state.Position, allowed);
            if (clampedPosition is not null)
            {
                position = clampedPosition.Value;
                clamped = true;
            }
        }

        if (!_world.TryGetComponent(entity.Value, out TransformComponent? transform))
        {
            RejectedOwnerStates++;
            return;
        }

        transform.Position = position;
        transform.RotationDegrees = state.RotationDegrees;
        if (!_acceptedOwnerStates.TryGetValue(state.NetworkId, out AcceptedOwnerState? entry))
        {
            entry = new AcceptedOwnerState();
            _acceptedOwnerStates[state.NetworkId] = entry;
        }

        entry.Position = position;
        entry.HostTick = _hostTick;

        if (clamped)
        {
            RejectedOwnerStates++;
            _host.Send(peerId, OwnerStateMessages.WriteOwnerCorrection(
                state.NetworkId, position, state.RotationDegrees, state.LinearVelocity));
        }
    }

    private void PruneOwnerStateTracking(EcsWorld world)
    {
        if (_acceptedOwnerStates.Count == 0)
        {
            return;
        }

        List<uint> stale = new();
        foreach (uint networkId in _acceptedOwnerStates.Keys)
        {
            if (FindEntityByNetworkId(world, networkId) is null)
            {
                stale.Add(networkId);
            }
        }

        foreach (uint networkId in stale)
        {
            _acceptedOwnerStates.Remove(networkId);
        }
    }

    private static Entity? FindEntityByNetworkId(EcsWorld world, uint networkId)
    {
        foreach ((Entity entity, NetworkIdentityComponent identity) in world.Query<NetworkIdentityComponent>())
        {
            if (identity.NetworkId.Value == networkId)
            {
                return entity;
            }
        }

        return null;
    }
}
