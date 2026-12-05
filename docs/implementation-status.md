# Implementation status

Updated: 2026-12-05.

This is the handoff for the next implementation agent. Work one section at a time. Do not use subagents. Do not enable Devin Review or other automated code-review analysis on this repository. Open PRs, but do not merge them unless William asks or merges them himself.

## What is merged

- Editor UI shell: Avalonia Workbench layout with dark graphite theme, orange selection, tool shelf, outliner, inspector, viewport, assets, console, and play-state UI.
- Runtime/rendering spike: `LuauEngine.Runtime` fixed timestep and `LuauEngine.Rendering` offscreen Veldrid renderer. The editor viewport displays live rendered frames through Avalonia bitmaps.
- Luau scripting spike: `LuauEngine.Scripting` wraps the pinned native Luau bridge. Scripts can be prepared once and called repeatedly. The viewport probe is driven by a prepared Luau script.
- ECS scene foundation: `LuauEngine.Scene` has scene documents, stable scene object IDs, typed components, strict JSON serialization, runtime ECS entities, hierarchy mapping, and scene instantiation.
- Networking transport: `LuauEngine.Networking` wraps LiteNetLib host/client setup behind engine-owned types with explicit polling.
- Transform replication spike: replication is opt-in through `NetworkReplicationComponent`. Host-assigned network entity IDs are bound to scene object IDs, and transform snapshots replicate to clients.
- Transform snapshots use LiteNetLib sequenced unreliable delivery. Bindings and control messages use reliable ordered delivery.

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

Current test count before the next section: 19 passing tests.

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

The next useful PR is client input commands and ownership. A spike was started but not finished or committed; do not look for it in `main`. Use these notes as the intended design, not as existing code.

### Input and ownership design

- Extend `NetworkReplicationComponent` with `AssignToJoiningPeer`.
- Extend `NetworkEntityBinding` with `OwnerPeerId`.
- Bump the replication protocol version because the binding layout changes.
- Add a reliable ordered welcome message from host to client containing the host-side peer ID. The client cannot infer that ID from LiteNetLib.
- When a peer joins, the host assigns it one unowned replicated entity marked `AssignToJoiningPeer`.
- When a peer disconnects, release that ownership and rebroadcast bindings.
- Add a sequenced unreliable client input command message. A command should contain a sequence number and clamped movement vector.
- Clients send one input command per fixed simulation step.
- The host queues input commands per peer. Do not mutate transforms directly inside the network receive event.
- During each fixed step, the host applies at most one queued input command per peer to the entity whose `NetworkIdentityComponent.OwnerPeerId` matches that peer.
- Ignore stale or duplicate input sequence numbers.
- Clamp input magnitude to 1 and reject non-finite values.
- Host authority is final. Client-side prediction is later work.

### Networking work after input/ownership

1. Dynamic spawn and destruction replication for runtime-created entities.
2. Snapshot rates and bandwidth control.
3. Input buffering and server reconciliation.
4. Client prediction for owned entities.
5. Interpolation for remote entities.
6. Structured disconnect reasons, timeouts, and session state.
7. Encryption, NAT traversal, and host migration only after the small-session model works.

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
