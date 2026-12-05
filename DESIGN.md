# Luau Engine design

Status: design draft. This document describes the intended engine. Nothing here is implemented yet.

## Vision

Luau Engine is a small 2D and 3D game engine for making online co-op games quickly. A creator opens a visual editor, builds a scene, attaches Luau scripts, presses play, and can test with another player over a network connection.

The engine takes two useful ideas from existing tools:

- Roblox makes creation fast. Objects, scripts, events, play mode, and multiplayer are close at hand.
- Unity makes project structure explicit. Scenes, prefabs, components, lifecycle methods, assets, and ownership rules are visible.

Luau Engine should sit between those two positions. It should be easier to start than Unity and more transparent than Roblox.

## Goals

1. Support both 2D and 3D games in one runtime.
2. Target macOS first.
3. Use real Luau for gameplay scripting.
4. Provide a visual editor with a scene hierarchy, inspector, viewport, asset browser, console, and play mode.
5. Use ECS internally for cache-friendly runtime state and explicit replication.
6. Make online co-op a core feature rather than a late addition.
7. Keep scripting approachable without hiding authority, ownership, or update order.
8. Use proven libraries for low-level work where writing them from scratch would not teach anything useful.
9. Keep the engine modular, readable, and practical for a solo developer.

## Non-goals for the first version

- Large persistent worlds.
- Massive player counts.
- A public server browser or matchmaking service.
- User account systems.
- A marketplace or plugin store.
- Full Roblox API compatibility.
- Mobile or console deployment.
- Advanced terrain editing.
- A full animation retargeting system.
- Photorealistic rendering.
- Visual scripting.
- Browser deployment.

Some of these may become valid later. They are excluded now because they would delay the core loop: build, play, join, iterate.

## Product experience

A creator should be able to follow this path:

1. Create a project.
2. Open a default scene.
3. Add a 3D object, sprite, camera, light, or empty entity.
4. Attach a Luau script component.
5. Press play.
6. See script errors with useful file, line, and entity context.
7. Edit the script and hot reload it.
8. Host a session.
9. Have another player join.
10. See replicated entities behave consistently on both sides.

The editor should favor direct manipulation. Select in the viewport, move with gizmos, inspect properties, edit scripts, and run the game without configuring a separate build step.

## High-level architecture

```mermaid
flowchart TD
    Editor[Avalonia editor] --> Runtime[C# runtime]
    Runtime --> Platform[Platform layer]
    Runtime --> Assets[Asset pipeline]
    Runtime --> ECS[ECS world]
    Runtime --> Renderer[Renderer abstraction]
    Runtime --> Physics[Physics layer]
    Runtime --> Audio[Audio layer]
    Runtime --> Network[Networking layer]
    ECS --> Scripts[Luau script host]
    Network --> ECS
    Physics --> ECS
    Scripts --> ECS
    Renderer --> Platform
    Audio --> Platform
```

The runtime owns the simulation. The editor is a control surface over project files, scenes, and running worlds. The script host is a first-class runtime system, but it never becomes the whole engine. Rendering, networking, physics, serialization, and platform integration stay in native C# systems.

## Core technology choices

| Area | Direction | Reason |
| --- | --- | --- |
| Language | Modern C# and .NET | Productive, typed, strong tooling, good libraries, familiar to the project owner |
| Scripting | Embedded Luau VM | Real Luau semantics, good sandboxing, fast gameplay scripting |
| Editor | Avalonia | Native-style desktop UI, strong C# integration, cross-platform potential |
| Scene model | Custom ECS | Tight control over replication, serialization, stable IDs, and editor commands |
| 3D physics | Proven C# physics library, likely BepuPhysics | Performance and correctness without writing a solver from scratch |
| Networking transport | LiteNetLib | Fits small real-time co-op sessions and passed loopback validation |
| Mesh format | glTF | Standard format with existing tooling |
| Scene format | Human-readable structured text | Reviewable, mergeable, and debuggable |
| First platform | macOS | Primary development target |
| Graphics backend | Veldrid behind an engine-owned renderer abstraction | Metal support, cross-platform backends, C# integration, and successful offscreen validation |

Veldrid is provisional because its public maintenance status is uncertain. The renderer abstraction must keep replacement practical if Metal validation or later platform work exposes a blocker.

## Runtime design

### Application loop

The runtime has a thin entry point and explicit phases:

1. Read platform input.
2. Process network input and connection events.
3. Advance fixed simulation steps.
4. Run variable-rate visual update systems.
5. Extract render state.
6. Render.
7. Publish network state.

Fixed simulation uses a clear timestep. Rendering can interpolate visual transforms when needed. Systems declare which phase they belong to rather than relying on accidental registration order.

### Platform layer

The platform layer owns window creation, input devices, filesystem access, audio devices, process information, and packaging details. Engine systems consume narrow interfaces instead of calling platform APIs directly.

macOS is the first target. Windows and Linux support should remain possible, but no system should pretend to be portable while making direct macOS assumptions everywhere.

### Renderer

2D and 3D share one renderer. A 2D game uses orthographic cameras, sprites, tile-friendly meshes, sorting layers, and 2D physics. A 3D game uses perspective cameras, meshes, materials, lights, and depth testing. This avoids two engines that happen to share a name.

The first rendering feature set is intentionally small:

- Colored and textured sprites.
- Static meshes.
- Perspective and orthographic cameras.
- Directional and point lights.
- Basic materials.
- Debug lines and shapes for editor gizmos.
- Viewport resize handling.
- Frame timing information.

Deferred rendering, skeletal animation, shadows, post-processing, particles, terrain, and advanced materials come later.

### Physics

Physics is a runtime system behind an engine interface. The interface exposes bodies, colliders, queries, collision events, and fixed-step synchronization with ECS transforms.

3D physics should use a proven library. 2D physics can start simpler, but it should still use consistent collision events and layer masks rather than becoming a pile of special cases.

Physics does not write directly to replicated state in a hidden way. Simulation systems decide what is authoritative, then replication publishes the result.

### Audio

The first audio layer needs:

- Loading sound assets.
- Positional and non-positional playback.
- Volume and pitch control.
- Stopping and looping sounds.
- Basic voice limiting.

Music buses, effects, mixing graphs, occlusion, and streaming are later work.

## ECS design

### Entities

Entities are stable runtime identifiers. They are not user-facing objects by themselves. The editor presents named nodes in a scene tree, while the runtime maps those nodes to entities.

Stable IDs need three forms:

- Project asset ID for scenes, prefabs, scripts, and imported assets.
- Scene object ID for objects saved inside a scene or prefab.
- Network entity ID for replicated runtime objects.

These IDs must not be casually interchangeable. Confusing them would make save files, undo, prefabs, and replication fragile.

### Components

Components are typed data containers. Scripts are components too. Components should be serializable when they appear in scenes or replication.

The first core components are likely to include:

- Name
- Transform
- Hierarchy parent reference
- Camera
- Sprite renderer
- Mesh renderer
- Light
- Script
- Rigid body
- Collider
- Network identity
- Network ownership

### Systems

Systems operate over explicit component queries. They declare:

- Their update phase.
- Their read and write dependencies where practical.
- Whether they run on server, client, editor, or all contexts.
- Whether they participate in fixed or variable update.

This is more useful than a magical system scheduler. A small engine benefits from explicit order and visible ownership.

### Hierarchy

Scene hierarchy is an editor-friendly tree. It is not an inheritance model and it is not a replacement for components. Parenting primarily controls transform composition and organization.

The hierarchy must support:

- Reparenting.
- Ordered children.
- Prefab instances.
- Editor-only nodes.
- Runtime-created entities that do not save back to the scene.

### Serialization

Scenes and prefabs serialize as structured, human-readable data. Every serialized component has a schema version. Unknown fields fail loudly rather than disappearing silently.

Serialization has two separate forms:

- Project serialization for scenes, prefabs, input settings, project settings, and asset metadata.
- Network serialization for compact replicated state and input commands.

They solve different problems and should not be forced into one format.

## Luau scripting

### Why embed Luau

The engine should embed the real Luau VM. Transpiling Luau to C# would create a second language with surprising behavior. Dynamic tables, metamethods, closures, coroutines, module caching, and runtime typing all become edge cases. Using the real VM keeps the language honest.

The likely structure is:

1. Compile Luau as a small native library.
2. Expose a narrow C ABI wrapper.
3. Call that wrapper from C# through P/Invoke.
4. Keep ownership of VM memory and lifecycle in one runtime module.
5. Expose engine APIs through explicit registrations.

### Script components

A script asset can be attached as a component. The editor exposes serialized fields declared by the script. Runtime instances receive lifecycle calls at explicit times.

An illustrative script shape:

```lua
local Movement = {}

function Movement:start()
	self.speed = 6
end

function Movement:fixed_update(dt)
	local move = input.axis("move")
	local velocity = vector3(move.x, 0, move.y) * self.speed
	self.body.velocity = velocity
end

function Movement:destroy()
end

return Movement
```

This example is directional, not final API design.

### API style

The API should mix Roblox's approachability with Unity's clarity.

From Roblox:

- Simple value types such as vectors and colors.
- Signals and event connections.
- Fast access to common services.
- Quick play/iterate workflow.

From Unity:

- Explicit lifecycle methods.
- Explicit fixed update.
- Script components on scene objects.
- Prefabs and serialized fields.
- Clear separation between edit-time and play-time state.

The API should avoid hidden global mutation. Namespaces such as `input`, `time`, `scene`, `network`, and `assets` are easier to document and sandbox than a large pile of globals.

### Authority and capabilities

Scripts run in a context:

- Shared scripts can run on server and client.
- Server scripts can mutate authoritative state.
- Client scripts can read replicated state, render local effects, and send input or requests.
- Editor scripts are separate and must never run accidentally inside exported games.

The script API should make authority visible. A script should not need to guess whether it owns state.

### Sandboxing

Luau scripts must not receive unrestricted host access. File IO, process control, network access, reflection, and arbitrary native interop are blocked unless a narrowly defined capability grants access.

This matters even for small co-op. A host should not execute game scripts with unconditional control over the host process.

### Errors and iteration

Script errors need:

- File path and line number.
- Entity or asset context where available.
- A readable stack trace.
- Editor console display.
- Failure isolation so one broken script does not silently corrupt the whole world.

Hot reload is a core workflow feature. It should reload script modules deliberately, recreate script instances where needed, and preserve serialized component state when the schema still matches.

## Editor design

### Avalonia shell

Avalonia owns editor chrome:

- Menus
- Dock panels
- Scene hierarchy
- Inspector
- Asset browser
- Console
- Project settings
- Preferences
- Dialogs
- Debug panels

The game renderer draws into a viewport surface hosted by Avalonia. This integration is one of the highest-risk parts of the project and must be proven before full implementation.

If embedded rendering is unreliable, the fallback is a separate native render window controlled by the editor process. That fallback is less elegant, but it does not invalidate the editor architecture.

### Play mode

Play mode is explicit:

- Edit mode owns saved scene state.
- Entering play mode snapshots the scene.
- Play mode simulates a runtime world.
- Leaving play mode discards runtime mutation and restores the edit snapshot.
- Networking can be tested with local peer instances where practical.

Play mode should not save runtime state by accident.

### Editor commands

Editor mutations go through commands. Commands provide:

- Undo and redo.
- Selection restoration.
- Dirty state tracking.
- Consistent inspector behavior.
- Future multi-user editing hooks.

Directly mutating scene data from random UI controls would make undo unreliable.

### Viewport tools

The first viewport needs:

- Selection.
- Translate, rotate, and scale gizmos.
- Camera orbit, pan, and zoom.
- Grid snapping.
- Debug entity picking.
- Basic scene statistics.

More advanced editor visualization can wait.

## Networking design

### Multiplayer model

The first networking model is small co-op sessions. One peer acts as the authoritative host or server. Clients connect directly or through a relay later. The host simulates authoritative state.

This design fits games with a handful of players. It does not attempt to solve large persistent servers.

### Authority

The host owns the simulation truth. Clients send input commands and requests. Clients do not mutate replicated authoritative state directly.

State falls into categories:

- Server-authoritative state.
- Client-owned predicted state.
- Client-local cosmetic state.
- Editor-only state.

These categories should be explicit in schemas and APIs.

### Replication

Replication is component-based. Components opt into replication through schema metadata. Replication needs:

- Creation and destruction of network entities.
- Reliable ordered events for important structural changes.
- Unreliable frequent state updates where interpolation is appropriate.
- Delta compression or dirty tracking eventually.
- Interest management only when the first co-op model needs it.

Do not build large-world interest management before the small-session model works.

### Prediction and interpolation

Clients interpolate remote entities from recent server state. Local player prediction is opt-in because prediction depends on game-specific movement and reconciliation rules.

The runtime should provide hooks for:

- Input command buffering.
- Client-side prediction.
- Server reconciliation.
- Snapshot interpolation.
- Network ownership transfer where a game explicitly allows it.

The engine should not promise fully automatic prediction. That promise usually breaks when real games arrive.

### Security boundary

The host must validate client requests. Scripts should treat client input as untrusted data. Engine APIs should avoid implicit trust based only on object ownership.

This is not anti-cheat for competitive games. It is basic protection against malformed input, accidental corruption, and unsafe script execution.

## Asset pipeline

### Asset types

The first asset types are:

- Luau scripts
- Scenes
- Prefabs
- Textures
- Meshes
- Audio
- Materials
- Input maps
- Project settings

### Import model

Assets keep stable IDs in sidecar metadata or a project index. The exact mechanism is an open implementation detail, but the requirement is fixed: renaming or moving an asset must not break every reference.

Imported assets produce cached runtime data. Source files remain the editable truth.

### Project layout

A project may look like this:

```text
GameProject/
  project.luauengine
  assets/
    scripts/
    scenes/
    prefabs/
    textures/
    meshes/
    audio/
  cache/
  exports/
```

The cache is disposable. Project and asset files are reviewable. Exports are generated output.

## Data model and API boundaries

The engine needs strong boundaries between these models:

- Editor scene tree.
- ECS runtime world.
- Script object view.
- Serialized scene data.
- Network entity data.

These models are related, but they are not the same. Mapping between them should happen in explicit adapter systems. That prevents the editor hierarchy, ECS performance layout, Luau tables, disk format, and network packets from entangling each other.

## Testing strategy

Testing has several layers:

1. Unit tests for serialization, ECS behavior, schema migration, network encoding, and utility modules.
2. Headless runtime tests for fixed-step simulation and script lifecycle.
3. Integration tests for scene loading, hot reload, physics events, and replication.
4. Golden-file tests for scene and prefab serialization.
5. Manual editor testing on macOS.
6. Networked vertical-slice testing with at least two peers.

The project should have formatting, linting, type checking, and tests wired into CI once code exists.

## Milestones

### Milestone 0: architecture spike

Prove the risky technology combination before building broad systems.

Acceptance criteria:

- Avalonia application opens on macOS.
- Renderer draws inside or beside the editor.
- Luau VM executes a script from C#.
- Input moves an object.
- Two peers exchange state over UDP.
- Findings are written down as implementation decisions.

### Milestone 1: runtime foundation

Build the basic runtime shell.

Acceptance criteria:

- Application lifecycle and fixed timestep work.
- Modules initialize in explicit order.
- Logging and diagnostics exist.
- Basic windowing and input work.
- Headless runtime tests can run.

### Milestone 2: renderer foundation

Build a small shared 2D/3D renderer.

Acceptance criteria:

- Orthographic and perspective cameras work.
- Textured sprites render.
- Static meshes render.
- Debug lines render.
- Resize handling works.
- Frame timing is visible in debug tooling.

### Milestone 3: ECS and scenes

Build the simulation state model.

Acceptance criteria:

- Entities, components, and systems work.
- Hierarchy transforms work.
- Scenes save and load.
- Prefabs instantiate.
- Stable IDs survive save/load.
- Undo-friendly editor commands can mutate scenes.

### Milestone 4: editor MVP

Build enough editor to create a simple scene.

Acceptance criteria:

- Hierarchy, inspector, viewport, console, and asset browser exist.
- Selection and transform gizmos work.
- Scene save/load works.
- Edit/play mode separation works.
- Layout is usable on macOS.

### Milestone 5: Luau integration

Make scripts useful in the editor and runtime.

Acceptance criteria:

- Script components execute lifecycle methods.
- Modules load through the asset pipeline.
- Script errors report file and line.
- Hot reload works for simple scripts.
- Script serialized fields appear in the inspector.
- Sandbox restrictions are enforced.

### Milestone 6: co-op networking

Prove authoritative multiplayer.

Acceptance criteria:

- One peer can host and another can join.
- Network entities spawn and despawn.
- Replicated components update.
- Remote entities interpolate.
- Client input reaches the host.
- Disconnects are visible and recoverable.
- Script APIs distinguish server, client, and shared contexts.

### Milestone 7: vertical slices

Build small test games, not full products.

Acceptance criteria:

- One 2D co-op sample proves sprites, input, physics, scripts, and replication.
- One 3D co-op sample proves meshes, cameras, physics, scripts, and replication.
- Both can be opened, edited, played, and exported from the editor.

## Main risks

### Avalonia viewport integration

This is the largest editor risk. It must be tested before committing to the full editor architecture.

### Luau native interop

The VM embedding model is technically straightforward but easy to make unsafe. Lifetime, memory ownership, error handling, and native library packaging need careful boundaries.

### Renderer backend choice

macOS rendering choices are constrained. OpenGL is not a good long-term base. The backend must handle Metal directly or through a proven abstraction.

### ECS complexity

ECS can become an architecture exercise rather than a tool. The implementation should stay small and serve editor, replication, serialization, and runtime needs.

### Networking scope

Networking can consume the entire project. The first target is a small authoritative co-op session. Anything bigger is a later design.

### Editor scope

A Studio-like editor is a product on its own. The first version should be narrow: hierarchy, inspector, viewport, assets, console, play mode, scripts, and basic gizmos.

## First implementation principles

1. Prove integration risks before polishing systems.
2. Keep modules small and replaceable.
3. Use explicit schemas and versions.
4. Fail loudly when assets or scripts are invalid.
5. Keep authority visible in script APIs.
6. Build vertical slices instead of only infrastructure.
7. Do not recreate all of Roblox.
8. Do not let editor polish outrun runtime correctness.

## Decision log

| Decision | Choice | Status |
| --- | --- | --- |
| Implementation language | C# and modern .NET | Accepted |
| Game scripting | Real embedded Luau VM | Accepted |
| Transpilation | Do not transpile Luau to C# | Accepted |
| Editor toolkit | Avalonia | Accepted, pending viewport spike |
| Scene architecture | Custom ECS | Accepted |
| Editor presentation | Familiar scene tree over ECS | Accepted |
| Platform | macOS first | Accepted |
| Dimensions | Shared 2D/3D core | Accepted |
| Multiplayer | Small co-op sessions | Accepted |
| Authority | Host/server authority | Accepted |
| API style | Balance of Roblox and Unity | Accepted |
| Renderer backend | Metal-compatible abstraction | Open spike |
| Physics library | Proven library, likely BepuPhysics for 3D | Open spike |
| Network transport | Reliable UDP library | Open spike |
