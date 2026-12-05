# Networking foundation

Status: initial transport layer.

`LuauEngine.Networking` wraps LiteNetLib behind small engine-owned host and client types. The first API deliberately supports only reliable ordered binary messages because that is the delivery mode needed for initial session control and entity replication messages.

## Current model

- `NetworkHost` listens on a UDP port, accepts peers that present the session key, assigns temporary numeric peer IDs, polls events explicitly, and sends binary payloads to connected peers.
- `NetworkClient` connects to one host with the session key, polls events explicitly, and sends binary payloads to the host.
- Neither type owns a background thread. The runtime decides when to call `Poll`, which keeps networking deterministic inside the fixed or frame update loop.
- LiteNetLib peer and reader types stay inside the networking assembly.

Peer IDs are session-local transport IDs. They are not scene object IDs or replicated network entity IDs.

## Not implemented yet

- Host migration, NAT traversal, encryption, timeouts exposed as structured session state, disconnect reasons, unreliable channels, fragmentation policy, input commands, snapshots, interpolation, prediction, and entity replication.
