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
| `on_migrated(self)` | On a new host right after host migration restores synced script fields. |

### Sandboxing and error isolation

- Scripts run in a sandboxed Luau 0.749 VM with no filesystem, OS, or socket access.
- Each callback call has a 50 ms thread-CPU budget.
- Runtime errors disable only the failing script instance and log the file path, entity name, and frame number to the editor Output panel.

## World coordinate conventions

- Left-handed coordinate system: `+X` right, `+Y` up, `+Z` forward.
- Rotations are Euler angles in degrees applied in Z, then X, then Y order.
- Vectors use native Luau `vector.create(x, y, z)` (with `.x`, `.y`, `.z` components).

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
- `input.key_down(keyName) -> boolean` (for example `"W"`, `"Space"`, `"LeftShift"`, `"F1"`)
- `input.mouse_position() -> (number, number)` (viewport pixels, origin top-left)
- `input.mouse_delta() -> (number, number)` (pixels moved since previous frame)
- `input.mouse_down(button) -> boolean` (`"left"`, `"right"`, or `"middle"`)
- `input.mouse_pressed(button) -> boolean`
- `input.wheel() -> number`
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

- `audio.play(clipAssetId, position?) -> number` (one-shot sound by `.wav` asset GUID, optional 3D world position)
- `audio.play_source(entity)` (starts the entity's `AudioSourceComponent`)
- `audio.stop_source(entity)` (stops the entity's `AudioSourceComponent`)

### `scene`

- `scene.find(name) -> EntityId?` (first entity matching `name`, ordered by entity ID)
- `scene.name(entity) -> string?`
- `scene.exists(entity) -> boolean`
- `scene.destroy(entity)` (queues entity and its children for removal at end of `update()`)

### `state`

Shared key-value store replicated automatically from host to clients in multiplayer sessions:

- `state.get(key) -> number | string | boolean | nil`
- `state.set(key, value)` (pass `nil` to remove a key)

### `render`

- `render.set_color(entity, hexColor)` (tints an entity using a `#RRGGBB` string)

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

### `log`

- `log.info(message)`
- `log.warn(message)`
- `log.error(message)`
