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

Snapshot delivery currently uses reliable ordered messages for simplicity. It must move to a sequenced unreliable channel before real gameplay. Input commands, ownership, interpolation, prediction, dynamic spawn/destruction replication, bandwidth control, and snapshot rates remain missing.

## Links

- Uses the LiteNetLib behavior validated in [[Architecture Validation]].
- Will replicate state from the [[Scene ECS Model]].
- Will expose authority and ownership to [[Luau Scripting]].
