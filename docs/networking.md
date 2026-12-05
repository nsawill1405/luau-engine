# Networking foundation

Status: initial transport layer.

`LuauEngine.Networking` wraps LiteNetLib behind small engine-owned host and client types. The first API deliberately supports only reliable ordered binary messages because that is the delivery mode needed for initial session control and entity replication messages.

## Current model

- `NetworkHost` listens on a UDP port, validates the session key and protocol version during connection, assigns temporary numeric peer IDs, polls events explicitly, and sends binary payloads to connected peers.
- `NetworkClient` connects to one host with the session key and protocol version, polls events explicitly, tracks `Idle`, `Connecting`, and `Connected` state, and sends binary payloads to the host.
- Neither type owns a background thread. The runtime decides when to call `Poll`, which keeps networking deterministic inside the fixed or frame update loop.
- LiteNetLib peer and reader types stay inside the networking assembly.

## Session handshake and disconnects

The first connection packet carries the session key and replication protocol version. A host rejects a wrong key as `Rejected` and a wrong version as `ProtocolMismatch` before replication messages are parsed. Disconnects are exposed as `NetworkDisconnectReason` values, including `ConnectionFailed`, `Timeout`, `Kicked`, `HostShutdown`, `RemoteClosed`, and `LocalStop`. `NetworkSettings` controls ping, connection retry, reconnect-delay, and disconnect-timeout timing. Clients expose the last disconnect reason, session state changes, and round-trip time; hosts expose per-peer round-trip time and `Kick`.

Peer IDs are session-local transport IDs. They are not scene object IDs or replicated network entity IDs.

## Transform replication spike

`TransformReplicationHost` scans instantiated scene entities that opt in with `NetworkReplicationComponent`, assigns distinct network entity IDs, sends a binding from network entity ID to scene object ID, and broadcasts float-based transform snapshots. `TransformReplicationClient` uses the binding to attach network identities to its local scene entities and applies later snapshots to their transforms.

This proves the authority and ID-mapping path for static scenes. Snapshot delivery uses the sequenced unreliable transport channel, while scene bindings and control messages remain reliable ordered. Snapshots are split to fit one unreliable packet each, sent at a configurable tick rate, and contain only changed transforms between periodic keyframes. Hosts still need interpolation, prediction, and server reconciliation.

## Not implemented yet

- Host migration, NAT traversal, encryption, fragmentation policy, and bandwidth control. Input commands, prediction, interpolation, and dynamic spawn replication exist in the networking assembly but still need game-facing integration and hardening.
