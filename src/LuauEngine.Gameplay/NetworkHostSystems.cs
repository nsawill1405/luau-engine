using LuauEngine.Networking;
using LuauEngine.Runtime;
using LuauEngine.Scene;

namespace LuauEngine.Gameplay;

// runs first in the host system order: pumps the transport, applies queued peer input into the
// shared remote-input state, and spawns or destroys the per-player template as peers come and go
public sealed class NetworkHostInputSystem : IGameSystem
{
    private readonly INetworkHostTransport host;
    private readonly TransformReplicationHost replication;
    private readonly NetworkInputState remoteInput;
    private readonly NetworkPlayerTemplate? playerTemplate;
    private readonly Dictionary<int, Entity> playerEntities = new();
    private readonly Dictionary<int, int> peerSlots = new();
    private readonly Action<string>? log;
    private EcsWorld? world;

    public NetworkHostInputSystem(
        INetworkHostTransport host,
        TransformReplicationHost replication,
        NetworkInputState remoteInput,
        NetworkPlayerTemplate? playerTemplate,
        Action<string>? log = null)
    {
        this.host = host;
        this.replication = replication;
        this.remoteInput = remoteInput;
        this.playerTemplate = playerTemplate;
        this.log = log;
        host.PeerConnected += OnPeerConnected;
        host.PeerDisconnected += OnPeerDisconnected;
    }

    public void Start(GameContext context)
    {
        world = context.World;
    }

    public void FixedUpdate(GameContext context, double fixedDeltaSeconds)
    {
        host.Poll();
        // the callback only fires for entities with an owner, so the peer id is always present;
        // scripts then read the recorded command through the net api
        replication.ApplyQueuedInputs(context.World, (entity, command) =>
        {
            if (context.World.TryGetComponent(entity, out NetworkIdentityComponent? identity) &&
                identity.OwnerPeerId is not null)
            {
                remoteInput.RecordApplied(identity.OwnerPeerId.Value, command);
            }
        });
    }

    public void Update(GameContext context, double deltaSeconds)
    {
        host.Poll();
    }

    public void Stop()
    {
    }

    public IReadOnlyDictionary<int, Entity> PlayerEntities => playerEntities;

    private void OnPeerConnected(int peerId)
    {
        if (playerTemplate is null)
        {
            return;
        }

        // after a host migration the reconnecting owner's entity is already in the world with its
        // ownership restored, so adopt it instead of spawning a second copy
        if (world is not null)
        {
            foreach ((Entity candidate, NetworkIdentityComponent identity) in world.Query<NetworkIdentityComponent>())
            {
                if (identity.OwnerPeerId == peerId && world.TryGetComponent(candidate, out NetworkSpawnComponent? _))
                {
                    int existingSlot = peerSlots.Count == 0 ? 0 : peerSlots.Values.Max() + 1;
                    peerSlots[peerId] = existingSlot;
                    playerEntities[peerId] = candidate;
                    log?.Invoke("peer " + peerId + " reconnected; player adopted");
                    return;
                }
            }
        }

        // the lowest free slot keeps players two metres apart even after earlier peers leave
        int slot = 0;
        while (peerSlots.Values.Contains(slot))
        {
            slot++;
        }

        peerSlots[peerId] = slot;
        double offsetX = playerTemplate.Position.X + (2.0 * slot);
        Vector3 position = new(offsetX, playerTemplate.Position.Y, playerTemplate.Position.Z);
        Entity entity = replication.Spawn(playerTemplate.SpawnKey, position, playerTemplate.RotationDegrees, peerId);
        playerEntities[peerId] = entity;
        log?.Invoke("player joined as peer " + peerId);
    }

    private void OnPeerDisconnected(int peerId, NetworkDisconnectReason reason)
    {
        remoteInput.RemovePeer(peerId);
        peerSlots.Remove(peerId);
        if (!playerEntities.Remove(peerId, out Entity entity))
        {
            return;
        }

        // a script may have destroyed the entity already, which is the only time it lacks an identity
        bool stillSpawned = world is not null
            && world.Entities.Contains(entity)
            && world.TryGetComponent(entity, out NetworkIdentityComponent? _);
        if (stillSpawned)
        {
            replication.Destroy(entity);
        }

        log?.Invoke("peer " + peerId + " left; player destroyed");
    }
}

// runs last in the host system order, after physics: transform snapshots and shared-state diffs
public sealed class NetworkHostReplicationSystem : IGameSystem
{
    private readonly TransformReplicationHost replication;
    private readonly HashSet<string> dirtyStateKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<ScriptInstanceStateKey, Dictionary<string, ScriptStateValue>> lastSentScriptState =
        new();
    private ScriptGameSystem? scripts;
    private uint tick;

    public NetworkHostReplicationSystem(TransformReplicationHost replication)
    {
        this.replication = replication;
    }

    // the script system is built after the network transport in PlaySession, so it attaches late
    public void AttachScripts(ScriptGameSystem? scriptSystem)
    {
        scripts = scriptSystem;
        if (scripts is not null)
        {
            scripts.SharedStateChanged += key => dirtyStateKeys.Add(key);
        }
    }

    public void Start(GameContext context)
    {
    }

    public void FixedUpdate(GameContext context, double fixedDeltaSeconds)
    {
        tick++;
        replication.ExpireMigrationReservations();
        replication.SendSnapshotIfDue(context.World, tick);
        FlushStateDiff();
        FlushScriptStateDiff();
    }

    public void Update(GameContext context, double deltaSeconds)
    {
    }

    public void Stop()
    {
    }

    // full copies for late joiners go right after the manifest, which the replication host
    // sends in its own peer-connected handler subscribed before ours
    public void SendFullStateTo(int peerId)
    {
        if (scripts is null)
        {
            return;
        }

        replication.SendSharedStateTo(peerId, ScriptGameSystem.ToWireDiff(scripts.SharedState));
        if (lastSentScriptState.Count > 0)
        {
            replication.SendScriptStateTo(peerId, SnapshotScriptState());
        }
    }

    // scripts declare fields with net.sync; each fixed step the host reads them and ships only
    // what changed since the last send, keyed so values survive migration
    private void FlushScriptStateDiff()
    {
        if (scripts is null)
        {
            return;
        }

        List<ScriptInstanceStateUpdate> diff = new();
        foreach (ScriptInstanceStateUpdate update in scripts.ExtractSyncedInstanceStates())
        {
            lastSentScriptState.TryGetValue(update.Key, out Dictionary<string, ScriptStateValue>? sent);
            Dictionary<string, ScriptStateValue> changed = new(StringComparer.Ordinal);
            foreach (KeyValuePair<string, ScriptStateValue> field in update.Fields)
            {
                if (sent is null ||
                    !sent.TryGetValue(field.Key, out ScriptStateValue? previous) ||
                    !previous.Equals(field.Value))
                {
                    changed[field.Key] = field.Value;
                }
            }

            if (changed.Count == 0)
            {
                continue;
            }

            Dictionary<string, ScriptStateValue> merged = sent is null
                ? new Dictionary<string, ScriptStateValue>(StringComparer.Ordinal)
                : new Dictionary<string, ScriptStateValue>(sent, StringComparer.Ordinal);
            foreach (KeyValuePair<string, ScriptStateValue> field in changed)
            {
                merged[field.Key] = field.Value;
            }

            lastSentScriptState[update.Key] = merged;
            diff.Add(new ScriptInstanceStateUpdate(update.Key, changed));
        }

        if (diff.Count > 0)
        {
            replication.SendScriptStateToAll(diff);
        }
    }

    private IReadOnlyList<ScriptInstanceStateUpdate> SnapshotScriptState()
    {
        List<ScriptInstanceStateUpdate> snapshot = new();
        foreach (KeyValuePair<ScriptInstanceStateKey, Dictionary<string, ScriptStateValue>> pair in lastSentScriptState)
        {
            snapshot.Add(new ScriptInstanceStateUpdate(
                pair.Key,
                new Dictionary<string, ScriptStateValue>(pair.Value, StringComparer.Ordinal)));
        }

        return snapshot;
    }

    private void FlushStateDiff()
    {
        if (scripts is null || dirtyStateKeys.Count == 0)
        {
            return;
        }

        Dictionary<string, SharedStateValue> diff = ScriptGameSystem.ToWireDiff(dirtyStateKeys, scripts.SharedState);
        dirtyStateKeys.Clear();
        replication.SendSharedStateToAll(diff);
    }
}
