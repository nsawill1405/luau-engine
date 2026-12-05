# Networking foundation

Status: initial transport layer.

`LuauEngine.Networking` wraps LiteNetLib behind small engine-owned host and client types. The first API deliberately supports only reliable ordered binary messages because that is the delivery mode needed for initial session control and entity replication messages.

## Current model

- `NetworkHost` listens on a UDP port, accepts peers that present the session key, assigns temporary numeric peer IDs, polls events explicitly, and sends binary payloads to connected peers.
- `NetworkClient` connects to one host with the session key, polls events explicitly, and sends binary payloads to the host.
- Neither type owns a background thread. The runtime decides when to call `Poll`, which keeps networking deterministic inside the fixed or frame update loop.
- LiteNetLib peer and reader types stay inside the networking assembly.

Peer IDs are session-local transport IDs. They are not scene object IDs or replicated network entity IDs.

## Transform replication spike

`TransformReplicationHost` scans instantiated scene entities that opt in with `NetworkReplicationComponent`, assigns distinct network entity IDs, sends a binding from network entity ID to scene object ID, and broadcasts float-based transform snapshots. `TransformReplicationClient` uses the binding to attach network identities to its local scene entities and applies later snapshots to their transforms.

This proves the authority and ID-mapping path for static scenes. Snapshot delivery currently uses the reliable ordered transport for simplicity; game transform streams should move to a sequenced unreliable channel after the transport exposes one. Hosts still need input commands, ownership, interpolation, prediction, dynamic spawn/destruction replication, bandwidth control, and snapshot rates.

## Not implemented yet

- Host migration, NAT traversal, encryption, timeouts exposed as structured session state, disconnect reasons, unreliable or sequenced channels, fragmentation policy, input commands, interpolation, prediction, dynamic spawn/destruction replication, and bandwidth control.
