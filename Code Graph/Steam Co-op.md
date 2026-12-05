---
title: Steam Co-op
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Steam Co-op

`LuauEngine.Networking.Steam` runs engine sessions through Steam lobbies and SteamNetworkingSockets P2P. It depends on Steamworks.NET.AnyCPU 2026.165.2 (MIT, net8.0, ships `libsteam_api.dylib` for osx-arm64), and every Steamworks type stays inside this assembly. Gameplay and the editor only see `SteamPlatform`, `SteamLobbyHost`, `SteamLobbyClient`, `SteamMigrationTransportFactory`, `SteamLobbyOptions`, `SteamSettings` and `SteamLaunchArguments`.

`SteamPlatform.Initialize` starts Steam for an app id. The default is 480, Valve's Spacewar test app, and `LUAU_ENGINE_STEAM_APP_ID` overrides it. It sets `SteamAppId` and `SteamGameId` with libc `setenv` (on Unix, `Environment.SetEnvironmentVariable` never reaches the native `getenv`), so no `steam_appid.txt` is needed, then calls `SteamAPI.InitEx` and `InitRelayNetworkAccess`. A failed init or a library that will not load becomes an unavailable platform with a `FailureReason` and never throws. `Poll` pumps callbacks, `LobbyJoinRequested` reports accepted invites, and `Dispose` shuts Steam down.

The transports reach Steam through the internal `ISteamBackend`. It covers lobby create, join, leave, data, members, owner and set owner, join requests, P2P listen, connect, accept, close, reliable and unreliable send and receive, connection status, ping, local Steam id, persona name, and the invite overlay. `SteamworksBackend` is the real implementation. The tests use `FakeSteamNetwork` and `FakeSteamBackend` (in the test project). They simulate several users, lobbies with owner hand-off, P2P connections with queued status callbacks, held unreliable delivery and crashes, so no test touches the real Steam client. `tools/LuauEngine.SteamSmoke` is the only real-Steam check, and it is run by hand.

`SteamLobbyHost` implements `INetworkHostTransport`. `Start` creates a lobby (friends-only by default, eight members) and opens a P2P listen socket. As the lobby owner it writes `engine=luau-engine`, the protocol version and the scene name as lobby data. It rejects incoming connections from Steam ids outside the lobby with an application close reason. An accepted connection gets a session-local peer id only after its hello frame (protocol version, member token, can-host flag) matches, and a wrong protocol is closed as `ProtocolMismatch`. Every frame has a one-byte type. Reliable payloads use Steam's reliable sends. Sequenced payloads carry a four-byte counter on unreliable sends, and the receiver drops anything not newer than the last counter it accepted, with wrap-around comparison. `GetMaxSequencedPayloadSize` is 1200 bytes, one SDR datagram, minus that five-byte header. Steam's 512 KB message limit caps reliable frames. `BroadcastAndFlush` sends flush frames that clients acknowledge, because Steam has no per-message delivery events. Close reasons 1000 to 1004 map to `LocalStop`, `Rejected`, `ProtocolMismatch`, `Kicked` and `HostShutdown`. A connection that worked and then failed maps to `Timeout`, and one that never connected maps to `ConnectionFailed`. Steam relays and encrypts, so these sessions have no join code.

`SteamLobbyClient` implements `INetworkClientTransport`. `JoinLobby` enters the lobby and checks the engine marker (`Rejected`) and the protocol version (`ProtocolMismatch`). It then connects P2P to the lobby owner, sends the hello, and counts as connected when the host's accepted frame arrives. RTT comes from the connection's real-time status. When a close is reported, the client and host first read every message still queued on the connection, so a `HostLeaving` that arrives just before `HostShutdown` still starts a migration. Ending a session keeps the lobby seat so a migration can use it. `Stop` and `Dispose` leave the lobby.

Migration endpoints are Steam ids. Before leaving, the old host calls `PrepareHandOver` and sets the lobby owner to the plan's first successor. `SteamMigrationTransportFactory.StartHost` starts a successor `SteamLobbyHost` on the same lobby, which opens a listen socket and writes lobby data once it owns the lobby. It also marks the client's lobby seat as handed to that host, so stopping the old client does not leave the lobby. Members connect to the plan's successor even if Steam picked a different owner after a timeout. A member that Steam made owner passes ownership to the plan's candidate when it reconnects. Steam play sessions always use a `HostMigrator`, and the can-host flag in the hello decides whether a member is a successor.

## Links

- Implements the transport seam in [[Co-op Networking]].
- Driven from the Network menu in [[Editor Shell]].
