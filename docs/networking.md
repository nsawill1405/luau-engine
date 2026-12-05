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

## Encrypted sessions and join codes

Setting `NetworkSettings.JoinCode` turns on encryption. `JoinCode.Generate` makes 16 random bytes shown as 26 Crockford base32 characters in dash groups, and `JoinCode.Parse` accepts them in any case with or without dashes. `JoinCode.ToString` never prints the code. Host and client must both use the same code: a plaintext client and an encrypted host reject each other, and a wrong code ends as `AuthenticationFailed` on both sides. The host reports failed handshakes through `HandshakeFailed` because those peers never become session peers.

The handshake runs inside the transport, so replication code is unchanged. The client sends an ephemeral P-256 public key in the connection request. The host answers with its own ephemeral key and a confirmation tag, the client checks the tag and answers with its own, and only then do `Connected` and `PeerConnected` fire. Every payload after that is sealed with AES-256-GCM, with separate keys and replay counters per direction and per delivery channel.

## NAT introducer

`NatIntroducer` and the `tools/LuauEngine.Introducer` console app (`--port`, default 7777) introduce clients to hosts by room. The room id is a hash of the join code, so the introducer never learns the code. Hosts call `RegisterWithIntroducer` and refresh during `Poll`; clients call `ConnectThroughIntroducer`, which punches through and then runs the normal encrypted handshake. No introduction within `IntroductionTimeoutMs` ends as `IntroductionFailed`. Tests only cover loopback, so behaviour behind real NATs, especially symmetric NATs, is unproven, and there is no relay fallback.

## Host migration

Clients that set `NetworkSettings.MigrationListenPort` can take over a session when its host leaves or times out. Each membership has a random 16-byte member token. In encrypted sessions the token and the advertised port travel sealed inside `ClientFinished`, and the host records the membership only after that message verifies. In plaintext dev sessions they stay in the connection request. The host broadcasts a reliable migration plan on every join and leave: a session id, a generation, the next network id, and every member in join order with token, peer id and endpoint. An endpoint is `Direct(address, port)`, `Introducer(host, port)` or `Steam(steam id)`, and members with an endpoint are the successors. When the host registered with an NAT introducer, every successor's endpoint is that introducer.

`TransformReplicationHost.LeaveWithMigration` sends the plan and a `HostLeaving` message, waits up to a second for every peer to acknowledge it, and stops. A host timeout also starts a migration. A deliberate `Stop` without `HostLeaving`, a kick, a rejection or an authentication failure never does. Each client wraps its `TransformReplicationClient` in a `HostMigrator` and calls `HostMigrator.Poll` instead of `NetworkClient.Poll`. Successors get slots of `MigrationCandidateTimeoutMs` each in plan order. The member whose slot comes up becomes host, and everyone else keeps trying that slot's candidate until the slot ends, then tries the next. The new host listens on its advertised port with the same join code and connection key (and, in an introducer session, registers with the same introducer under the same room id) and resumes from its last manifest, so network ids, spawned entities and destroyed scene objects carry over and reconnecting clients keep their local entities. Reconnecting members get their entities back by token. The new host's own entities become host entities, and entities of members who do not return within the reconnect window become unowned. `MigrationStarted`, `MigrationCompleted(becameHost)` and `MigrationFailed` report progress, and a migration with no reachable candidate ends as `NetworkDisconnectReason.MigrationFailed`.

`HostMigrator` does not know which transport it runs on. An `IMigrationTransportFactory` starts the successor's host for its endpoint and reconnects the existing client to each candidate. `LiteNetLibMigrationTransportFactory` handles direct and introducer endpoints (members of an introducer session reconnect through the introducer with their old token), and `SteamMigrationTransportFactory` handles Steam ids.

Limits: only transforms, ownership and spawned entities move across. Game state outside replication is not migrated, and input sequences and snapshot ticks restart on the new host. Direct successors must be reachable at the address the old host saw them on. Game code that listens to `NetworkClient.Disconnected` also sees each failed candidate attempt and should check `HostMigrator.IsMigrating`.

## Migration in play sessions

`NetworkPlayOptions` carries an optional `MigrationListenPort` for client sessions. When it is set, the session wraps its replication client in a `HostMigrator`, polls through it in the client network system, and ignores candidate-attempt disconnects while `IsMigrating` is true. If the migration completes with the session still a client, nothing else changes. If it completes with the session becoming host, the session switches in place without rebuilding the world: physics worlds are created for the kinds the scene uses and sync from the migrated transforms, the script system's everyone-filter lifts so authority instances start (everyone instances keep running untouched), the client network system swaps out for the host input and replication systems through the game loop's insert/remove API, and reconnecting peers keep their existing player entities instead of getting fresh spawns. Shared state needs no copying because clients already hold the replicated copy. The editor join flow opts in with a `JoinMigrationPort` property (default one above the host port), the console logs the handover, and the status chip flips to hosting with the join code unchanged. A host that stops with peers connected calls `LeaveWithMigration` first, so editor-hosted sessions survive the editor that started them.

## Transport seam

Replication, snapshots, migration and play sessions talk to `INetworkHostTransport` and `INetworkClientTransport`. `NetworkHost` and `NetworkClient` (LiteNetLib) implement them, and so do the Steam lobby transports. Protocol version 9 marks the endpoint plan format and the sealed membership in `ClientFinished`.

## Steam co-op

`LuauEngine.Networking.Steam` (Steamworks.NET.AnyCPU 2026.165.2) hosts sessions in Steam lobbies over SteamNetworkingSockets P2P. Steam relays and encrypts the traffic, so there is no join code or port. `SteamPlatform` starts Steam on first use for app 480 (Spacewar) unless `LUAU_ENGINE_STEAM_APP_ID` says otherwise. If Steam is not running it reports why and never throws. `SteamLobbyHost` creates a friends-only lobby, writes the engine marker, protocol version and scene name as lobby data, and accepts only lobby members whose hello carries the same protocol version. `SteamLobbyClient` joins by lobby id, by an accepted invite or by a `+connect_lobby <id>` launch argument. It checks the lobby data and connects to the lobby owner. Unreliable sends carry a small sequence header so stale packets are dropped, which gives sequenced delivery. Host migration uses Steam ids as endpoints. A leaving host gives lobby ownership to the plan's first successor, and members always follow the plan's order, even when Steam picked a different owner after a timeout.

The editor's Network menu has Host on Steam, Invite Friends… and Join Steam Lobby…. To test with a friend:

1. Both people run the editor from source with the Steam client open and signed in. App 480 needs no setup, but both accounts must be friends for a friends-only lobby.
2. The host opens the scene and picks Network > Host on Steam. The console prints the lobby id, and the status chip tooltip shows it too.
3. The host picks Invite Friends… and invites the friend from the overlay. The overlay may not appear for apps Steam did not launch, so the host can also send the lobby id in a chat.
4. The friend picks Network > Join Steam Lobby… and pastes the id. An invite accepted from Steam chat also joins automatically once the friend's editor has started Steam (after any Steam menu item), or at launch through `+connect_lobby <id>`.
5. The chips read `Steam · Hosting · 2 players` and `Steam · Client · n ms`. If the host stops, the friend's editor takes over the lobby.

Steam shows both players as playing Spacewar while the editor has Steam running.

## Not implemented yet

- Migration of game state outside replication, a relay for LiteNetLib peers that cannot punch through, fragmentation policy, and bandwidth control. Prediction and server reconciliation still need game-facing integration and hardening.

## Owner-authoritative replication

`NetworkReplicationComponent.Authority` (`host` or `owner`, default `host`) decides who simulates a replicated entity. With `owner`, the client that owns the entity runs its scripts and simulates it as the only dynamic body in its local physics world, streaming position, rotation and velocity to the host every fixed step. The host treats the entity as kinematic — contacts still push other bodies and triggers still fire — validates the travel against `MaxOwnerSpeed` (default 20 m/s, plus half a metre of slack, scaled by elapsed host steps), clamps over-fast updates onto the movement direction and corrects the owner with a teleport. Everything else on the client is kinematic and follows replication, so the overlap between the two simulations stays exact. Unowned or host-owned entities behave exactly like host authority.

## Synced script state

Scripts declare instance fields for replication with `net.sync(self, ...)` and `net.sync_entity(self, ...)` inside `start()` (number, string up to 1 KB, boolean, vector, nil; entity fields hold entity handles). The host replicates diffs every fixed step; clients store them, and when a host migration restarts authority instances on the new host the values restore — entity references translate back to local handles — before `on_migrated()` runs. Instances already running on the migrating client keep their live state. Fields on entities with neither a network id nor a scene object id do not sync. Since restoration happens after `start()` runs, use shared state rather than synced fields for guards that `start()` itself depends on.
