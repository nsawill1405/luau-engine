---
title: Script System
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Script System

`ScriptGameSystem` in `src/LuauEngine.Gameplay` runs the Luau scripts attached to entities through `ScriptComponent`. It owns one sealed `LuauRuntime` (see [[Luau Scripting]]), caches one `LuauModule` per script asset id, and creates one instance per entity with `self.entity` (the numeric id) and `self.name` seeded. Scripts are plain Lua tables; every lifecycle method is optional.

## Lifecycle

| Method | When it runs |
| --- | --- |
| `start()` | once when the instance appears, before its first update |
| `update(dt)` | every rendered frame, in entity-id order |
| `fixed_update(dt)` | every fixed step, in entity-id order, before the physics step |
| `destroy()` | when the entity leaves the world, and once more never again |
| `on_contact_began(other)` etc | queued during the physics step, dispatched at the start of the next `FixedUpdate` |

System order is Script, then physics, then Audio, so `fixed_update` can steer the step about to happen. Contact and trigger callbacks (`on_contact_began`, `on_contact_ended`, `on_trigger_entered`, `on_trigger_exited`) fire on both entities' instances with the other entity id. 2D physics events route to the same callbacks.

Every `ScriptLogEntry` carries `Frame` and `FixedStep`, the `GameTime` counters when it was logged (both 0 inside `start()` before the first tick). Errors never escape the loop: a `LuauScriptException` disables only that instance and goes to the log sink with the asset path, entity name, and the `chunk:line` traceback. A missing or invalid script asset is logged once and the entity is skipped. The call budget (50 ms default) stops runaway loops the same way. `scene.destroy` is deferred to the end of the current update; the instance's `destroy()` runs first and children are destroyed through `HierarchyComponent`.

## Engine API

Entity arguments are numbers. Vectors are Luau vectors. Type errors name the function and argument index.

| Namespace | Functions |
| --- | --- |
| `transform` | `get_position` `set_position` `get_rotation` `set_rotation` `get_scale` `set_scale` `translate` `forward` `right` `up` |
| `input` | `axis(name)` `action_down(name)` `action_pressed(name)` `key_down(key)` `mouse_position()` `mouse_delta()` `mouse_down(button)` `mouse_pressed(button)` `wheel()` `screen_size()` |
| `time` | `delta()` `fixed_delta()` `now()` `frame()` |
| `physics` | `velocity` `set_velocity` `impulse` `raycast(origin, direction, maxDistance [, mask])` |
| `physics2d` | `velocity` `set_velocity` `impulse` `raycast` `overlap_box(center, size [, mask])` `overlap_circle(center, radius [, mask])` |
| `audio` | `play(clipId [, position])` `play_source(e)` `stop_source(e)` |
| `scene` | `find(name)` `name(e)` `exists(e)` `destroy(e)` |
| `state` | `get(key)` `set(key, value)` for number, string, boolean or nil |
| `render` | `set_color(e, "#RRGGBB")` |
| `ui` | `color(r, g, b [, a])` `text(text, x, y [, size [, anchor]])` `rect(x, y, w, h [, anchor])` |
| `net` | `mode()` `owner(e)` `local_entity()` `axis(e, name)` `action_down(e, name)` `action_pressed(e, name)` |
| `log` | `info(msg)` `warn(msg)` `error(msg)`; `print` also reaches the sink |

Details worth knowing:

- `input.action_pressed` is phase-aware: inside `fixed_update` it reads the fixed-step latch, inside `update` the frame edge, so a tap between fixed steps is seen exactly once in each. `input.mouse_pressed` works the same way.
- Mouse functions live in `ScriptGameSystem.MouseApi.cs`. `mouse_position`, `mouse_delta` and `screen_size` return two numbers (x, y or width, height) in pixels with the origin top-left. `mouse_delta` and `wheel` are this frame's totals. Button names are exactly `left`, `right` or `middle`; anything else raises a Luau error naming the function.
- `transform.forward` follows the world convention (left-handed, +Z forward, +X right) through `Rotation.FromEulerDegrees`.
- `physics` functions error when no `PhysicsWorld` is running; `physics2d` does the same for `PhysicsWorld2D`. 2D vectors use x and y; z is ignored. `raycast` returns entity, point, normal, distance or nil. Overlaps return a Lua list of entity ids.
- `audio.play` returns the voice id, or 0 when voice limiting rejects it. The script system primes `AudioSystem.Update` in its own `Start`, so `play_source` works inside `start()`.
- `state` is shared by every script in the world and cleared on `Stop`.
- `render.set_color` writes the runtime-only `ColorTintComponent`, which [[Rendering]]'s extractor multiplies into the base color. The scene validator rejects it in saved scenes.
- `ui` is immediate mode and only valid inside `update()`; calls in any other phase raise a Luau error. Positions are reference pixels on a 1280x720 frame scaled by framebuffer height / 720. Anchors are `top_left` `top` `top_right` `left` `center` `right` `bottom_left` `bottom` `bottom_right` (unknown names raise), measured inward with the element aligned to the point. `ui.color` tints later calls in the same script call and resets to white at the start of each. Non-finite numbers raise. Elements land in the system's `HudFrame`, which clears at the start of every `Update`; `HudLayout.Resolve(hud, width, height)` is the pure function that produces [[Rendering]]'s `RenderOverlay` for a real framebuffer size.
- `net` reads the network session the script system runs in (see [[Co-op Networking]]). `net.mode()` returns `"offline"`, `"host"` or `"client"`. `net.owner(e)` is the owning peer id or nil. `net.local_entity()` is the entity the local peer owns, or nil offline and on the host. The input-style functions fall back to the plain `input` functions for unowned or locally owned entities; for an entity owned by a remote peer they read that peer's last applied input command instead, with `action_pressed` as the rising edge between consecutive commands. One predicate, `NetworkScriptHooks.DrivenNetworkIds`, decides which unowned entities may read local input: null means all of them (offline play and the original host), while a migrated host sets it to its own pre-migration network ids, so the departed host's entities read zero/false instead of following the new host's keyboard. `net.local_entity()` is nil offline and on an original host, the owned entity on a client, and the pre-migration entity on a migrated host. Only the `move` axis and the `jump`, `fire` and `interact` actions travel over the wire; other names still validate against the input map. Authority scripts (`run_on` absent or `"authority"`) run offline and on the host; `"everyone"` scripts also run on clients, where replicated shared state is applied before scripts each step.
- Script tables are number arrays at the ABI level through `luau_bridge_call_push_number_array`.

## Runner integration

`PlaySession` in Gameplay owns the full live-run wiring: input, the game loop, physics worlds chosen by `ScenePhysicsKinds`, scripts, and audio, with the system order Script, physics, Audio. Both runners share it. `SceneSimulation` passes the asset database and the silent output; the final frame's HUD renders into the output PNG and its text strings land in the JSON as `hud`; script logs land in the RunScene JSON as `scriptLogs` with `frame` and `fixedStep`, error-level entries are repeated under `scriptErrors`, and script errors never change the exit code. MCP `run_scene` returns the same shape. Editor play mode passes `AudioOutput.Default` in the real app and silent output in tests, its viewport draws the session HUD at the viewport's pixel size (edit mode draws no HUD), and its console prefixes each script line with the frame, like `[f 412]`. `PlaySession` also takes optional `NetworkPlayOptions` (offline, host or client) that reshape the wiring: host mode adds input application before scripts and snapshot plus shared-state broadcasting after physics, client mode drops physics, runs only `everyone` scripts, interpolates replicated transforms, applies replicated shared state into `state`, and sends the local input command each fixed step. The detail lives in [[Co-op Networking]].


Animation callbacks are fixed-step events. `SpriteAnimationSystem` marks `FinishedClip` when a non-looping clip completes, and `ScriptGameSystem.DispatchAnimationEvents` calls `on_animation_finished` before `fixed_update` on that same step. The callback sees the completed clip before state-machine transitions move on.

One-shot sound handles exposed to Luau are opaque script ids, not raw `SoundHandle` ids. `ScriptGameSystem` maps each script handle to the generationed runtime handle so scripts can stop or retune exactly the sound they started without touching a recycled voice.

Mouse scripting includes viewport-normalized position, bounds checks, horizontal wheel deltas, back/forward buttons, and `input.mouse_ray`, which builds a world ray through the active scene camera using the same extraction logic as rendering.

## Links

- Builds on the sandboxed runtime in [[Luau Scripting]].
- Driven by the [[Game Loop and Input]] fixed-step order.
- Reads input through the same latch [[Game Loop and Input]] documents.
- Steps alongside [[Physics]] and [[Audio]].

## Owner-authoritative scripting

`ScriptGameSystem.InstanceSkip` (entity + run-on mode, evaluated every step) and `ExtraEligibility` decide which instances run where. On the host, scripts on entities a remote peer owns with owner authority are skipped. On a client, authority scripts run only on entities the client owns with owner authority — everything else stays `everyone`-only. The rules live in `NetworkAuthorityRules` and are wired once in `PlaySession.ConfigureAuthorityScriptRules`; ownership changes take effect the next step.

## Synced instance state

`net.sync(self, ...)` and `net.sync_entity(self, ...)`, called inside `start()`, declare instance fields that survive host migration. Each fixed step the host reads the declared fields of authority instances (`ScriptGameSystem.ExtractSyncedInstanceStates`) and replicates diffs over a reliable channel, keyed by (entity key, script asset id) where the entity key is the network id when replicated, else the scene object id — entities with neither never sync. Clients store values in `ScriptStateStore` without applying them. When a migration restarts an authority instance on the new host, `start()` runs first (declarations happen there), then the stored values restore — entity references translate back to local entity handles, unresolvable ones become nil — and `on_migrated()` runs if defined. Because restore happens after `start()`, scripts cannot use synced fields to guard work inside `start()` itself; shared state, which is already in place before instances start, is the tool for that (see coin.luau's counting).
