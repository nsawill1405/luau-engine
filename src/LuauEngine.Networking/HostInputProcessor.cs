using LuauEngine.Scene;

namespace LuauEngine.Networking;

internal sealed class HostInputProcessor
{
    private readonly InputCommandQueue _inputQueue = new();
    private readonly Dictionary<int, uint> _lastProcessedSequences = new();

    public int RejectedInputCount { get; private set; }

    public int DroppedInputCount => _inputQueue.DroppedInputCount;

    public uint? GetLastProcessedInput(int peerId)
    {
        return _lastProcessedSequences.TryGetValue(peerId, out var sequence) ? sequence : null;
    }

    public void HandleMessage(int peerId, byte[] payload)
    {
        if (payload.Length == 0 || payload[0] != TransformReplicationMessages.InputCommandType)
        {
            return;
        }

        ClientInputCommand command;
        try
        {
            command = TransformReplicationMessages.ReadInputCommand(payload);
        }
        catch (NetworkReplicationException)
        {
            RejectedInputCount++;
            return;
        }

        if (!_inputQueue.TryEnqueue(peerId, command))
        {
            RejectedInputCount++;
        }
    }

    public void ApplyQueuedInputs(EcsWorld world, Action<Entity, ClientInputCommand> applyInput)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(applyInput);
        foreach (var peerId in _inputQueue.PeerIds.ToList())
        {
            if (!_inputQueue.TryDequeue(peerId, out var command))
            {
                continue;
            }

            _lastProcessedSequences[peerId] = command.Sequence;
            var ownedEntity = FindOwnedEntity(world, peerId);
            if (ownedEntity == null)
            {
                continue;
            }

            applyInput(ownedEntity.Value, command);
        }
    }

    public void RemovePeer(int peerId)
    {
        _inputQueue.RemovePeer(peerId);
        _lastProcessedSequences.Remove(peerId);
    }

    private static Entity? FindOwnedEntity(EcsWorld world, int peerId)
    {
        Entity? ownedEntity = null;
        var lowestNetworkId = uint.MaxValue;
        foreach (var (entity, identity) in world.Query<NetworkIdentityComponent>())
        {
            if (identity.OwnerPeerId != peerId)
            {
                continue;
            }

            if (ownedEntity == null || identity.NetworkId.Value < lowestNetworkId)
            {
                ownedEntity = entity;
                lowestNetworkId = identity.NetworkId.Value;
            }
        }

        return ownedEntity;
    }
}
