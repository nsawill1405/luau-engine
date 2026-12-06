# Luau scripting API

Scripts are `.luau` files stored under `assets/` and attached to scene objects with a `ScriptComponent`. Each script returns a table that becomes one instance per entity.

## Script structure and lifecycle

```luau
local player: ScriptComponent = {
	speed = 7,
}

function player:start()
	self.spawn = transform.get_position(self.entity)
end

function player:fixed_update(dt: number)
	local move = input.axis("move")
	local velocity = physics.velocity(self.entity)
	physics.set_velocity(self.entity, vector.create(move.x * self.speed, velocity.y, move.y * self.speed))
end

function player:update(dt: number)
	ui.color(1, 1, 1, 1)
	ui.text("Player active", 20, 20, 24, "top_left")
end

return player
```

Every instance automatically receives `self.entity` (its numeric `EntityId`) and `self.name` (its object name).

### Lifecycle callbacks

| Callback | When it runs |
| --- | --- |
| `start(self)` | Once when play mode starts (or when a networked entity spawns). |
| `fixed_update(self, dt)` | Before each fixed physics step (default 60 Hz). Use for movement, forces, and raycasts. |
| `update(self, dt)` | Once per rendered frame. Use for camera updates, immediate HUD drawing (`ui.text`, `ui.rect`), and ScreenGui updates. |
| `destroy(self)` | Before the entity is removed or when play mode stops. |
| `on_contact_began(self, other)` | When a solid 3D or 2D collision starts with `other`. |
| `on_contact_ended(self, other)` | When a solid 3D or 2D collision ends with `other`. |
| `on_trigger_entered(self, other)` | When an entity enters a trigger collider. |
| `on_trigger_exited(self, other)` | When an entity leaves a trigger collider. |
| `on_animation_finished(self)` | When the entity's non-looping sprite animation reaches its final frame. |
| `on_migrated(self)` | On a new host right after host migration restores synced script fields. |

### Sandboxing and error isolation

- Scripts run in a sandboxed Luau 0.749 VM with no filesystem, OS, or socket access.
- Each callback call has a 50 ms thread-CPU budget.
- Runtime errors disable only the failing script instance and log the file path, entity name, and frame number to the editor Output panel.

## Serialized script properties

Comment lines at the top of a script declare inspector-editable properties:

```luau
-- @field speed: number = 7
-- @field canJump: boolean = true
-- @field tag: string = "player"
-- @field spawnOffset: vector3 = 0, 1, 0
```

Supported types are `number`, `boolean` (alias `bool`), `string` and `vector3` (alias `vector`; defaults accept `x, y, z` or `vector.create(x, y, z)`). Each declaration appears as an editable field on the script component in the Inspector, and the edited values serialize into the scene file. At runtime every instance reads its own values as `self.speed`, `self.tag` and so on: defaults apply first, then per-object overrides from the scene, all before `start()` runs. Editing the script hot-reloads the declarations live.

## World coordinate conventions

- Left-handed coordinate system: `+X` right, `+Y` up, `+Z` forward.
- Rotations are Euler angles in degrees applied in Z, then X, then Y order.
- Vectors use native Luau `vector.create(x, y, z)` (with `.x`, `.y`, `.z` components).

## Project input remapping

The built-in bindings below are the default when a project has no `.inputmap` asset. Adding exactly one `.inputmap` replaces them for play mode and scripts; see [Input remapping](input-remapping.md).

## Default input map

| Name | Kind | Default bindings |
| --- | --- | --- |
| `"move"` | Axis | `A` / `Left` (-X), `D` / `Right` (+X), `S` / `Down` (-Y), `W` / `Up` (+Y) |
| `"jump"` | Action | `Space` |
| `"fire"` | Action | Left mouse button |
| `"interact"` | Action | `E` |
| `"pause"` | Action | `Escape` |

## Runtime namespaces

### `transform`

- `transform.get_position(entity) -> vector`
- `transform.set_position(entity, position)`
- `transform.get_rotation(entity) -> vector` (Euler degrees)
- `transform.set_rotation(entity, rotationDegrees)`
- `transform.get_scale(entity) -> vector`
- `transform.set_scale(entity, scale)`
- `transform.translate(entity, offset)`
- `transform.forward(entity) -> vector` (normalized world +Z)
- `transform.right(entity) -> vector` (normalized world +X)
- `transform.up(entity) -> vector` (normalized world +Y)

### `input`

- `input.axis(axisName) -> vector` (2D axis in `x, y, 0`)
- `input.action_down(actionName) -> boolean`
- `input.action_pressed(actionName) -> boolean`
- `input.action_released(actionName) -> boolean`
- `input.key_down(keyName) -> boolean` (for example `"W"`, `"Space"`, `"LeftShift"`, `"F1"`)
- `input.key_pressed(keyName) -> boolean`
- `input.key_released(keyName) -> boolean`
- `input.mouse_position() -> (number, number)` (viewport pixels, origin top-left)
- `input.mouse_delta() -> (number, number)` (pixels moved since previous frame)
- `input.mouse_down(button) -> boolean` (`"left"`, `"right"`, `"middle"`, `"back"`, or `"forward"`)
- `input.mouse_pressed(button) -> boolean`
- `input.mouse_released(button) -> boolean`
- `input.mouse_normalized_position() -> (number, number)` (`0..1` while inside the viewport)
- `input.mouse_in_viewport() -> boolean`
- `input.mouse_ray() -> (origin, direction)` (world-space ray through the mouse using the active scene camera)
- `input.wheel() -> number` (vertical wheel delta)
- `input.wheel_x() -> number` (horizontal wheel or trackpad delta)
- `input.wheel_y() -> number` (vertical wheel delta)
- `input.screen_size() -> (number, number)`

### `time`

- `time.delta() -> number` (last variable frame delta in seconds)
- `time.fixed_delta() -> number` (fixed physics step interval in seconds)
- `time.now() -> number` (total elapsed play time in seconds)
- `time.frame() -> number` (current frame counter)

### `physics` (3D BepuPhysics)

- `physics.velocity(entity) -> vector`
- `physics.set_velocity(entity, velocity)`
- `physics.impulse(entity, impulse)`
- `physics.raycast(origin, direction, maxDistance, layerMask?) -> (entity?, hitPoint?, hitNormal?, distance?)`

### `physics2d` (2D XY plane)

- `physics2d.velocity(entity) -> vector` (`vx, vy, 0`)
- `physics2d.set_velocity(entity, velocity)`
- `physics2d.impulse(entity, impulse)`
- `physics2d.raycast(origin, direction, maxDistance, layerMask?) -> (entity?, hitPoint?, hitNormal?, distance?)`
- `physics2d.overlap_box(center, size, layerMask?) -> { EntityId }`
- `physics2d.overlap_circle(center, radius, layerMask?) -> { EntityId }`

### `audio`

- `audio.play(clipAssetId, position?, volume?, pitch?) -> number` (one-shot sound; pass `nil` for position when only setting volume or pitch)
- `audio.stop(handle)`
- `audio.is_playing(handle) -> boolean`
- `audio.set_volume(handle, volume)` (finite and non-negative)
- `audio.set_pitch(handle, pitch)` (finite and positive)
- `audio.play_source(entity)` (starts the entity's `AudioSourceComponent`)
- `audio.stop_source(entity)` (stops the entity's `AudioSourceComponent`)

### `scene`

- `scene.find(name) -> EntityId?` (first entity matching `name`, ordered by entity ID)
- `scene.name(entity) -> string?`
- `scene.exists(entity) -> boolean`
- `scene.destroy(entity)` (queues entity and its children for removal at end of `update()`)
- `scene.spawn(prefabAssetId, position?, rotation?) -> EntityId?` (instantiates a `.prefab` asset by GUID string or project path, optionally placing its root at `position` with `rotation` Euler degrees; returns the new root entity, or `nil` when the asset is missing or not a prefab)

### `state`

Shared key-value store replicated automatically from host to clients in multiplayer sessions:

- `state.get(key) -> number | string | boolean | nil`
- `state.set(key, value)` (pass `nil` to remove a key)

### `render`

- `render.set_color(entity, hexColor)` (tints an entity using a `#RRGGBB` string)

### `particles`

Controls `ParticleEmitterComponent` emission on entities:

- `particles.set_enabled(entity, enabled)` (turns the emitter on or off)
- `particles.set_rate(entity, rate)` (particles per second, finite and `>= 0`)

Both error cleanly when the entity has no particle emitter.

### `tilemap`

- `tilemap.get_tile(entity, x, y) -> number` (tile id, or `0` outside the grid)
- `tilemap.set_tile(entity, x, y, tileId)` (`0` clears the cell)
- `tilemap.width(entity) -> number`
- `tilemap.height(entity) -> number`

Tile changes rebuild generated static 2D collision on the next fixed step. See [Tilemaps and grid levels](tilemaps.md).

### `animation`

- `animation.play(entity, clipName)`
- `animation.pause(entity)`
- `animation.resume(entity)`
- `animation.stop(entity)`
- `animation.set_speed(entity, speed)`
- `animation.set_state(entity, stateName)`
- `animation.current_state(entity) -> string`
- `animation.set_parameter(entity, parameterName, value)`
- `animation.get_parameter(entity, parameterName) -> number`
- `animation.current_clip(entity) -> string`
- `animation.current_frame(entity) -> number`
- `animation.is_playing(entity) -> boolean`

Sprite animation playback advances on the fixed timestep. State machines use numeric parameters and the reserved `finished` parameter. See [Sprite animation](sprite-animation.md).

### `ui`

Immediate-mode HUD drawing (valid only inside `update()`):

- `ui.color(red, green, blue, alpha?)` (channels in `0..1`)
- `ui.text(text, x, y, size?, anchor?)` (default `size = 32`, `anchor = "top_left"`)
- `ui.rect(x, y, width, height, anchor?)`

Valid anchor names: `"top_left"`, `"top"`, `"top_right"`, `"left"`, `"center"`, `"right"`, `"bottom_left"`, `"bottom"`, `"bottom_right"`.

ScreenGui component controls (valid in any script phase; see [ScreenGui and UI](screengui.md)):

- `ui.set_text(entity, text)`
- `ui.get_text(entity) -> string?`
- `ui.set_visible(entity, visible)`
- `ui.is_visible(entity) -> boolean`
- `ui.set_progress(entity, progress)` (clamped to `0..1`)
- `ui.set_bg_color(entity, hexColor, opacity?)`
- `ui.is_hovered(entity) -> boolean`
- `ui.is_clicked(entity) -> boolean`

### `net`

- `net.mode() -> "offline" | "host" | "client"`
- `net.owner(entity) -> number?` (owning peer ID, or `nil`)
- `net.local_entity() -> EntityId?` (the local peer's owned entity)
- `net.axis(entity, axisName) -> vector` (reads input for the entity's owner in co-op)
- `net.action_down(entity, actionName) -> boolean`
- `net.action_pressed(entity, actionName) -> boolean`
- `net.sync(self, ...fieldNames)` (call in `start()` to replicate scalar fields across host migration)
- `net.sync_entity(self, ...fieldNames)` (call in `start()` to replicate entity-handle fields across migration)

Synced values are written back onto the instance before `start()` runs on the new host, so a script can guard one-time setup:

```luau
function Script:start()
	net.sync(self, "initialized")
	if self.initialized == nil then
		self.initialized = true
		-- first-run setup only; skipped after a migration
	end
end
```

After `start()`, any fields the script reset are restored once more and `on_migrated()` runs.

### `log`

- `log.info(message)`
- `log.warn(message)`
- `log.error(message)`
