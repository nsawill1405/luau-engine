# Implementation status

Updated: 2026-12-05.

This is the handoff for the next implementation agent. Work one section at a time. Subagents are fine for independent parts. Do not enable Devin Review or other automated code-review analysis on this repository. Open PRs, but do not merge them unless William asks or merges them himself.

## What is merged

- Editor UI shell: Avalonia Workbench layout with cool grey surfaces and a Luau blue accent that only marks selection and the active tool. It has a floating viewport toolbar, outliner, inspector, viewport, assets, console, play-state UI, one colour per object type (`KindPalette`), and a status-bar network chip bound to `MainWindowViewModel.NetworkMode`.
- Runtime/rendering spike: `LuauEngine.Runtime` fixed timestep and `LuauEngine.Rendering` offscreen Veldrid renderer. The editor viewport displays live rendered frames through Avalonia bitmaps.
- Luau scripting spike: `LuauEngine.Scripting` wraps the pinned native Luau bridge. Scripts can be prepared once and called repeatedly. The viewport probe is driven by a prepared Luau script.
- ECS scene foundation: `LuauEngine.Scene` has scene documents, stable scene object IDs, typed components, strict JSON serialization, runtime ECS entities, hierarchy mapping, and scene instantiation.
- Networking transport: `LuauEngine.Networking` wraps LiteNetLib host/client setup behind engine-owned types with explicit polling.
- Transform replication spike: replication is opt-in through `NetworkReplicationComponent`. Host-assigned network entity IDs are bound to scene object IDs, and transform snapshots replicate to clients.
- Transform snapshots use LiteNetLib sequenced unreliable delivery. Bindings and control messages use reliable ordered delivery.
- Input and ownership (protocol version 2): the host sends each joining peer a welcome with its host-side peer ID, then gives it one unowned entity marked `AssignToJoiningPeer`. Ownership is released and handed to a peer with no entity when the owner disconnects, and bindings are rebroadcast. Clients send one clamped, sequenced input command per fixed step through `TransformReplicationClient.SendInput`. The host rejects stale, duplicate, non-finite and malformed commands and counts them in `RejectedInputCount`. Valid commands are queued per peer, and game code applies at most one per peer per fixed step through `TransformReplicationHost.ApplyQueuedInputs`.
- Spawn and destroy replication (protocol version 3): host and client register the same templates in a `NetworkSpawnRegistry`. `TransformReplicationHost.Spawn` and `Destroy` create and remove replicated runtime entities. Network IDs are never reused. One reliable entity manifest replaces scene bindings. It carries scene bindings, live spawned entities with their current transform, owners, and destroyed scene objects. The host rebroadcasts it whenever the replicated set or ownership changes, so late joiners get the full state. The client reconciles against the latest manifest, raises `EntitySpawned` and `EntityDestroyed`, and removes spawned entities on disconnect.
- Snapshot rates and bandwidth: snapshots are split to fit LiteNetLib's unreliable packet limit, sent every `SnapshotSettings.TicksPerSnapshot` ticks through `SendSnapshotIfDue`, and carry only changed transforms between keyframes. `LastSnapshotStats` reports what the last send cost.

## Main projects

- `src/LuauEngine.Editor` — Avalonia editor application.
- `src/LuauEngine.Editor.Core` — temporary observable editor scene/UI model.
- `src/LuauEngine.Runtime` — fixed timestep and simulation primitives.
- `src/LuauEngine.Rendering` — narrow offscreen renderer abstraction and Veldrid implementation.
- `src/LuauEngine.Scripting` — managed Luau VM wrapper around the native bridge.
- `src/LuauEngine.Scene` — ECS world, scene document, components, validation, and JSON serialization.
- `src/LuauEngine.Networking` — LiteNetLib transport and transform replication.
- `native/luau-bridge` — pinned Luau 0.749 native bridge.
- `tools/LuauEngine.StackValidation` — executable architecture smoke tests.
- `Code Graph` — current system map; keep it updated.

## Required local checks

Run these before pushing non-trivial changes:

```bash
dotnet format LuauEngine.sln --verify-no-changes
dotnet build LuauEngine.sln --configuration Release
dotnet test LuauEngine.sln --configuration Release --no-build
./tools/validate-stack.sh
python3 ~/repos/agent-vault/tools/style_lint.py <changed-cs-files>
```

Current test count before the next section: 70 passing tests.

If the machine only has a newer .NET runtime than net8.0, run the test and validation commands with `DOTNET_ROLL_FORWARD=Major`. Do not change the target framework for this.

## Task list

1. ✅ Validate engine architecture and dependency stack.
2. ✅ Prototype core runtime and rendering spike.
3. ✅ Integrate Luau scripting VM.
4. ✅ Build Avalonia editor UI shell.
5. ✅ Implement ECS scene model and serialization.
6. 🔨 Implement small co-op networking — in progress.
7. ⬜ Implement assets, physics, and audio foundations.
8. ⬜ Create playable 2D and 3D vertical slices.
9. ⬜ Migrate the editor’s temporary `SceneNode` document onto `LuauEngine.Scene`.

## Immediate next section: finish small co-op networking

Input commands, ownership, spawn/destroy replication, and snapshot rates and bandwidth control are done. Continue with the list below, starting with input buffering and server reconciliation. Keep host authority final.

`TransformReplicationHost.cs` is at 299 lines. Split it before adding more, for example by moving snapshot sending into its own class.

Snapshots are split below the unreliable packet limit, sent every `TicksPerSnapshot` fixed ticks, and carry only changed transforms between keyframes. The manifest stays full state and reliable because it is only sent on structural changes. A lost delta packet leaves an entity stale until the next keyframe, about one second at the default settings. Reconciliation work should add acknowledged ticks so this can be tightened.

### Remaining networking work

1. Input buffering and server reconciliation.
2. Client prediction for owned entities.
3. Interpolation for remote entities.
4. Structured disconnect reasons, timeouts, and session state.
5. Encryption, NAT traversal, and host migration only after the small-session model works.

## Important invariants

- Transport peer IDs, scene object IDs, runtime entity IDs, and network entity IDs are different. Never use one as another.
- Replication must be opt-in. Do not replicate every transform by default.
- Keep LiteNetLib types inside `LuauEngine.Networking`.
- Keep Veldrid types inside `LuauEngine.Rendering`.
- Keep Luau native interop inside `LuauEngine.Scripting` and `native/luau-bridge`.
- Scenes and prefabs use human-readable JSON. Network messages use compact binary payloads. Do not force one format to solve both jobs.
- Unknown scene component types, unsupported versions, and unknown serialized fields must fail loudly.
- Fixed-step simulation should stay deterministic and explicit. Networking uses explicit `Poll` calls rather than hidden background threads.

## Editor migration notes

The editor still uses `SceneNode`, `TransformState`, and `SceneComponent` in `LuauEngine.Editor.Core`. That is temporary UI state. The next editor integration should map or replace it with `SceneDocument` and typed components from `LuauEngine.Scene` instead of growing a parallel scene model.

Useful first slice:

1. Create a default `SceneDocument` behind the editor shell.
2. Render hierarchy from scene objects.
3. Keep observable view-model nodes as a thin adapter if needed for Avalonia binding.
4. Save/open scenes through `SceneSerializer`.
5. Preserve selection, duplicate/delete behavior, dirty state, and inspector editing.

## Validation notes

- `./tools/validate-stack.sh` currently passes fixed timestep, Veldrid rendering, Luau VM, and LiteNetLib loopback checks.
- Transform replication has loopback tests in `tests/LuauEngine.Editor.Tests/TransformReplicationTests.cs`.
- macOS CI has passed the native Luau build and Metal renderer validation in earlier PRs.
- Veldrid is provisional. Keep it isolated because its maintenance status is uncertain.
