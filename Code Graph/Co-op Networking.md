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

`TransformReplicationHost` and `TransformReplicationClient` add the first replication spike above the transport. The host assigns distinct network entity IDs to instantiated entities that opt in with `NetworkReplicationComponent`, binds those IDs to scene object IDs, and broadcasts compact float transform snapshots. The client uses the explicit binding to update matching local entities. Network entity IDs are therefore neither transport peer IDs nor scene object IDs.

Protocol version 3 adds ownership, client input, and runtime entity spawning. The host sends each joining peer its session-local peer ID before a full entity manifest. The manifest carries scene bindings, live spawned entities with their current transforms, and destroyed scene object IDs. The host rebroadcasts it whenever membership or ownership changes. `NetworkSpawnRegistry` holds the component templates shared by host and client. Hosts create runtime entities through `Spawn`, clients instantiate matching templates, and absent spawned entities are destroyed locally.

The host gives one unowned entity marked `AssignToJoiningPeer` to a peer that owns nothing, and reassigns that entity when the owner disconnects or the entity is destroyed. Clients send clamped sequenced input commands with monotonically increasing sequence numbers. The host queues valid commands per peer but never moves transforms in the receive handler. Game code applies at most one queued command per peer in each fixed step through `ApplyQueuedInputs`.

Wire writing is split by message family: `EntityManifestMessages`, `TransformSnapshotMessages`, and `ReplicationWire` for shared binary helpers. `ClientManifestReconciler` owns client-side manifest reconciliation. Snapshots are unreliable sequenced packets, so `TransformSnapshotMessages.WriteSnapshotPackets` splits them below the LiteNetLib single-packet limit. `SnapshotChangeTracker` sends keyframes on the first snapshot, at the configured interval, and after peer joins. Other snapshots contain only entries whose transforms changed, with `SnapshotStats` describing the last send.

Interpolation and prediction remain missing.

## Links

- Uses the LiteNetLib behavior validated in [[Architecture Validation]].
- Will replicate state from the [[Scene ECS Model]].
- Will expose authority and ownership to [[Luau Scripting]].
