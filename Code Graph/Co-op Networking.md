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

The transport is intentionally lower than replication. It does not yet know about entities, components, input commands, ownership, prediction, snapshots, or interpolation. Those belong in a replication layer above this API and should map scene/runtime entity IDs carefully rather than treating transport peer IDs as entity IDs.

## Links

- Uses the LiteNetLib behavior validated in [[Architecture Validation]].
- Will replicate state from the [[Scene ECS Model]].
- Will expose authority and ownership to [[Luau Scripting]].
