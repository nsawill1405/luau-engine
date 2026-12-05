---
title: Co-op Networking
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Co-op Networking

`LuauEngine.Networking` is the first engine-owned networking boundary. `NetworkHost` accepts keyed LiteNetLib peers and exposes session-local integer peer IDs. `NetworkClient` connects to one host. Both types use explicit `Poll` calls and reliable ordered binary payloads instead of background threads or exposed LiteNetLib types.

Sessions now use an application-level handshake: the client sends the session key and replication protocol version in LiteNetLib connection data, and the host rejects wrong keys or versions before a peer is created. `NetworkSettings` controls ping, connect retry, reconnect-delay, and disconnect-timeout timing. Disconnects surface as `NetworkDisconnectReason` values such as `Rejected`, `ProtocolMismatch`, `Kicked`, `HostShutdown`, `ConnectionFailed`, `Timeout`, and `LocalStop`; LiteNetLib types stay inside the transport wrappers. Clients track `Idle`, `Connecting`, and `Connected` session state plus round-trip time, while hosts can kick peers and inspect peer round-trip times.

`TransformReplicationHost` and `TransformReplicationClient` add the first replication spike above the transport. The host assigns distinct network entity IDs to instantiated entities that opt in with `NetworkReplicationComponent`, binds those IDs to scene object IDs, and broadcasts compact float transform snapshots. The client uses the explicit binding to update matching local entities. Network entity IDs are therefore neither transport peer IDs nor scene object IDs.

Protocol version 4 adds ownership, client input, runtime entity spawning, and per-peer input acknowledgements. The host sends each joining peer its session-local peer ID before a full entity manifest. The manifest carries scene bindings, live spawned entities with their current transforms, and destroyed scene object IDs. The host rebroadcasts it whenever membership or ownership changes. `NetworkSpawnRegistry` holds the component templates shared by host and client. Hosts create runtime entities through `Spawn`, clients instantiate matching templates, and absent spawned entities are destroyed locally.

The host gives one unowned entity marked `AssignToJoiningPeer` to a peer that owns nothing, and reassigns that entity when the owner disconnects or the entity is destroyed. Clients send clamped sequenced input commands with monotonically increasing sequence numbers. `HostInputProcessor` queues at most eight valid commands per peer, counts stale or malformed input as rejected, and counts overflow as dropped. Game code applies at most one queued command per peer in each fixed step through `ApplyQueuedInputs`. Every dequeued command becomes that peer's last processed input sequence, even when the peer currently owns no entity. Empty queues apply nothing, so input never repeats by accident.

Each snapshot header carries the last processed input sequence for the receiving peer. `SnapshotBroadcaster` writes packets separately for every peer because those acknowledgements differ. The client keeps sent commands in `PendingInputs` until a snapshot acknowledges them, records `LastAcknowledgedInput`, ignores acknowledgements beyond the highest sequence it sent, and clears the buffer on disconnect.

Client prediction is opt-in through `EnablePrediction`. The client applies each input to its owned entity immediately with the same movement callback the host uses. When a snapshot contains that entity, `OwnedEntityPredictor` restores the authoritative transform, replays the unacknowledged inputs, measures `LastPredictionError`, and raises `PredictionCorrected` for corrections above a tiny epsilon. Snapshot packets that omit the owned entity leave the predicted transform alone.

Remote entity interpolation is opt-in through `EnableInterpolation`. `RemoteTransformBuffer` keeps capped, tick-sorted transform samples and interpolates positions and scales linearly, with rotation taking the shortest path around zero degrees. `RemoteInterpolator` runs the delayed render clock and writes sampled transforms through `AdvanceInterpolation`. It inserts hold samples across delta-snapshot gaps, so a stationary entity does not smear movement across the ticks when it was absent. Interpolation covers every replicated entity except the predicted owned entity. Without prediction, the owned entity interpolates too. New entities still snap on their first sample, and there is no extrapolation past the newest sample.

Wire writing is split by message family: `EntityManifestMessages`, `TransformSnapshotMessages`, and `ReplicationWire` for shared binary helpers. `ClientManifestReconciler` owns client-side manifest reconciliation. Snapshots are unreliable sequenced packets, so `TransformSnapshotMessages.WriteSnapshotPackets` splits them below the LiteNetLib single-packet limit. `SnapshotChangeTracker` sends keyframes on the first snapshot, at the configured interval, and after peer joins. Other snapshots contain entries whose transforms changed within the configured redundant snapshot window, so one lost packet does not leave a stopped entity stale until the next keyframe. `SnapshotStats` sums packets and bytes across all peers for the last send.

Visual correction smoothing remains missing.

## Links

- Uses the LiteNetLib behavior validated in [[Architecture Validation]].
- Will replicate state from the [[Scene ECS Model]].
- Will expose authority and ownership to [[Luau Scripting]].
