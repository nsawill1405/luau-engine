---
title: Game Loop and Input
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Game Loop and Input

`LuauEngine.Runtime` owns engine input and the game loop. It references only `LuauEngine.Scene` and has no platform or library types.

## Input

- `Key` (letters, digits, arrows, Space, Enter, Escape, Tab, Backspace, shifts, controls, alts, F1 to F12, `Unknown`) and `MouseButton` (Left, Right, Middle).
- `InputState` takes host events (`KeyDown`, `KeyUp`, `MouseMove`, `MouseButtonDown` and `Up`, `MouseWheel`, `ReleaseAll` on focus loss, `ReleaseMouseButtons` on pointer capture loss, `SetScreenSize`) and answers `IsDown`, `WasPressed`, `WasReleased`, mouse position, delta, wheel and `ScreenSize`. Mouse positions and the screen size are pixels with the origin top-left. The screen size is zero until the host sets it. `Key.Unknown` is ignored; undefined enum values throw. Key auto-repeat does not press again.
- Frame edges last until `EndFrame`. A press and release inside one frame reports both.
- Fixed-step latch: `ButtonEdges<T>` keeps a second set of press and release edges that only `EndFixedStep` clears. `GameLoop` calls it after every fixed step. A tap in a frame with no fixed step stays latched until the next fixed step reads `WasPressedSinceLastFixedStep`, and only that one step sees it.
- `InputMap` is immutable and built from `InputAction` and `InputAxis` lists, so a future `.inputmap` file only needs to produce those lists. `InputBinding` is a key or a mouse button. `ActionDown`, `ActionPressed`, `ActionReleased`, `ActionPressedSinceLastFixedStep` and `Axis` (clamped to length 1) throw `KeyNotFoundException` with the name for unknown actions or axes. `InputMap.Default` has `move` (WASD and arrows), `jump` (Space), `fire` (left mouse), `interact` (E) and `pause` (Escape).
- `AvaloniaInputMapper` in the editor maps Avalonia keys and pointer updates onto these types. Editor play mode uses it for keys in `MainWindow` and for pointer buttons in `ViewportPanel.PlayInput.cs`; see [[Editor Shell]].

## Game loop

- `IGameSystem` has `Start`, `FixedUpdate`, `Update` and `Stop`, all no-ops by default.
- `GameContext` holds the `EcsWorld`, `InputState`, `InputMap` and `GameTime` (total and delta seconds, fixed delta, 1-based frame and fixed-step numbers).
- `GameLoop(world, systems, input, inputMap, GameLoopOptions)` defaults to a 1/60 s fixed step and at most 5 steps per frame. `Tick(frameSeconds)` runs input `BeginFrame`, the fixed steps through `FixedTimestepLoop` (each system's `FixedUpdate`, then `EndFixedStep`), `Update` on every system, then `EndFrame`. Systems run in registration order. The loop has no clock, so the same frame times and input give the same result.
- A system that throws is disabled and reported through `SystemFailed`. The other systems keep running.

## Gameplay adapters

`src/LuauEngine.Gameplay` references Runtime, Physics, Audio, Assets, Scene and Scripting. `ScriptGameSystem` runs entity scripts here; see [[Script System]]. `PlaySession` bundles one live run: an `InputState`, a `GameLoop` over the script, physics and audio systems, and the owned physics and audio objects, so RunScene and editor play mode share one wiring. `PhysicsGameSystem` syncs on `Start` and steps `PhysicsWorld` in `FixedUpdate`. `PhysicsGameSystem2D` does the same for `PhysicsWorld2D`. `AudioGameSystem` calls `AudioSystem.Update` each frame with a clip resolver from `AudioClipResolvers.For(assets)`. Callers own and dispose the wrapped worlds.

## Headless runner

`tools/LuauEngine.RunScene` loads a scene into a world, runs `PhysicsGameSystem` if the world has 3D physics components, `PhysicsGameSystem2D` if it has 2D ones (decided by `ScenePhysicsKinds`), `ScriptGameSystem` when the world has scripts (first, so scripts steer physics), and `AudioGameSystem` (always on the silent device) for `--frames` frames at `1 / --fps` seconds, sets the input screen size to `--width` by `--height`, replays an optional strict JSON input script (applied before that frame's tick), and can render the last frame to a PNG through `SceneRenderExtractor.Extract(world, ...)`. Each input script event has a zero-based `frame` and exactly one of `key` (an engine `Key` name, with `down`), `mouse` (`left`, `right` or `middle`, with `down`), `move` (`[x, y]` pixels) or `wheel` (a number). `InputScriptEventReader` rejects unknown or repeated fields, a missing or extra `down`, and malformed values; each event is a record (`KeyInputEvent`, `MouseButtonInputEvent`, `MouseMoveInputEvent`, `WheelInputEvent`) that applies itself to the `InputState`. It prints a JSON summary with frame and fixed-step counts, entity count, object positions, failed systems, script logs (each with the `frame` and `fixedStep` it was written in), script errors and warnings. Script errors never change the exit code; it exits 1 only when a system itself failed. MCP `run_scene` in [[Engine MCP Server]] calls the same `SceneRunner`. The editor viewport drives a `PlaySession` of its own in play mode; see [[Editor Shell]].

`GameLoop.RemoveSystem` and `GameLoop.InsertSystem` swap systems between ticks: removal runs the system's `Stop` right away, insertion runs its `Start`, and both reject unknown or duplicate systems. Host migration uses them to turn a client session into a host session in place, keeping the system order rules (input before scripts, replication after physics).


`SpriteAnimationSystem` runs before scripts in play sessions. It initializes `SpriteAnimatorComponent` runtime state from the initial state or clip, evaluates data-driven transitions once per fixed step, and advances active clips deterministically. Looping clips wrap clip time; non-looping clips stop on the final frame and set the reserved `finished` parameter. Scripts switch states, set transition parameters, or play clips manually through the `animation` namespace in [[Script System]].

## Links

- Steps [[Physics]] and [[Audio]] against the [[Scene ECS Model]].
- Renders running worlds through [[Rendering]].
- Builds on `FixedTimestepLoop` from the [[Runtime Rendering Spike]].
