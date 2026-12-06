using System.Text.Json;

namespace LuauEngine.Editor.Core.Services;

public static class LuauEngineDocs
{
    private const string PackagePrefix = "@luau-engine/global/";

    private static readonly IReadOnlyList<(string Symbol, string Doc)> Entries =
    [
        ("transform", "Read and modify entity positions, Euler degree rotations, scales, and basis directions."),
        ("transform.get_position", "Returns the entity's local position as a `vector`."),
        ("transform.set_position", "Sets the entity's local position (`vector`)."),
        ("transform.get_rotation", "Returns the entity's Euler rotation in degrees as a `vector`."),
        ("transform.set_rotation", "Sets the entity's Euler rotation in degrees (`vector`)."),
        ("transform.get_scale", "Returns the entity's local scale as a `vector`."),
        ("transform.set_scale", "Sets the entity's local scale (`vector`)."),
        ("transform.translate", "Adds `offset` (`vector`) to the entity's position."),
        ("transform.forward", "Returns the entity's normalized world forward direction (+Z)."),
        ("transform.right", "Returns the entity's normalized world right direction (+X)."),
        ("transform.up", "Returns the entity's normalized world up direction (+Y)."),

        ("input", "Read local keyboard, mouse, action, and axis input."),
        ("input.axis", "Returns a 2D input axis (e.g. `\"move\"`) packed into a `vector` (x, y, 0)."),
        ("input.action_down", "Returns `true` while the named action (e.g. `\"jump\"`) is held."),
        ("input.action_pressed", "Returns `true` on the frame or fixed step the action was pressed."),
        ("input.action_released", "Returns `true` on the frame or fixed step the action was released."),
        ("input.key_down", "Returns `true` while the named key (e.g. `\"W\"`, `\"Space\"`, `\"LeftShift\"`) is held."),
        ("input.key_pressed", "Returns `true` on the frame or fixed step the key was pressed."),
        ("input.key_released", "Returns `true` on the frame or fixed step the key was released."),
        ("input.mouse_position", "Returns `(x, y)` mouse position in viewport pixels (origin top-left)."),
        ("input.mouse_delta", "Returns `(dx, dy)` mouse movement since the previous frame in pixels."),
        ("input.mouse_down", "Returns `true` while `\"left\"`, `\"right\"`, or `\"middle\"` mouse button is held."),
        ("input.mouse_pressed", "Returns `true` on the frame or fixed step the mouse button was pressed."),
        ("input.mouse_released", "Returns `true` on the frame or fixed step the mouse button was released."),
        ("input.mouse_normalized_position",
            "Returns `(x, y)` mouse position normalized to the viewport, usually `0..1`."),
        ("input.mouse_in_viewport", "Returns `true` while the mouse position is inside the viewport bounds."),
        ("input.mouse_ray",
            "Returns `(origin, direction)` for a world-space ray through the mouse using the active scene camera."),
        ("input.wheel", "Returns the vertical scroll wheel delta for the current frame."),
        ("input.wheel_x", "Returns the horizontal scroll wheel or trackpad delta for the current frame."),
        ("input.wheel_y", "Returns the vertical scroll wheel delta for the current frame."),
        ("input.screen_size", "Returns `(width, height)` of the game viewport in pixels."),

        ("time", "Read frame delta, fixed timestep delta, elapsed seconds, and frame number."),
        ("time.delta", "Returns the last variable frame delta time in seconds."),
        ("time.fixed_delta", "Returns the fixed physics step interval in seconds."),
        ("time.now", "Returns total elapsed play time in seconds."),
        ("time.frame", "Returns the current rendered frame number."),

        ("physics", "Interact with the 3D Bepu physics world (velocities, impulses, raycasts)."),
        ("physics.velocity", "Returns the 3D linear velocity (`vector`) of a rigidbody entity."),
        ("physics.set_velocity", "Sets the 3D linear velocity (`vector`) of a rigidbody entity."),
        ("physics.impulse", "Applies an instantaneous 3D impulse (`vector`) to a dynamic rigidbody."),
        ("physics.raycast", "Casts a 3D ray and returns `(entity, hitPoint, hitNormal, distance)` or `nil`."),

        ("physics2d", "Interact with the 2D physics world (velocities, impulses, raycasts, overlaps)."),
        ("physics2d.velocity", "Returns the 2D linear velocity of an entity as `vector(vx, vy, 0)`."),
        ("physics2d.set_velocity", "Sets the 2D linear velocity of an entity using `velocity.x` and `velocity.y`."),
        ("physics2d.impulse", "Applies an instantaneous 2D impulse using `impulse.x` and `impulse.y`."),
        ("physics2d.raycast", "Casts a 2D ray and returns `(entity, hitPoint, hitNormal, distance)` or `nil`."),
        ("physics2d.overlap_box", "Returns an array of entity IDs overlapping the 2D box."),
        ("physics2d.overlap_circle", "Returns an array of entity IDs overlapping the 2D circle."),

        ("tilemap", "Read and mutate TilemapComponent grid cells at runtime."),
        ("tilemap.get_tile", "Returns the tile id at integer cell `(x, y)`, or `0` outside the map."),
        ("tilemap.set_tile", "Sets the tile id at integer cell `(x, y)`; `0` clears the cell and rebuilds collision."),
        ("tilemap.width", "Returns the tilemap width in cells."),
        ("tilemap.height", "Returns the tilemap height in cells."),

        ("animation", "Control SpriteAnimatorComponent clip playback and data-driven animation state machines."),
        ("animation.play", "Plays a named `.spriteanim` clip from the first frame."),
        ("animation.pause", "Pauses the current sprite animation without resetting its time."),
        ("animation.resume", "Resumes a paused sprite animation."),
        ("animation.stop", "Stops playback and returns to the first frame of the current clip."),
        ("animation.set_speed", "Sets the non-negative playback speed multiplier."),
        ("animation.set_state", "Activates a named state from the `.spriteanim` state machine."),
        ("animation.current_state", "Returns the active animation state machine state, or an empty string."),
        ("animation.set_parameter", "Sets a numeric animation state machine parameter. " +
            "The reserved `finished` parameter becomes `1` when a non-looping clip completes."),
        ("animation.get_parameter", "Returns a numeric animation state machine parameter, or `0` when unset."),
        ("animation.current_clip", "Returns the active or initial sprite animation clip name."),
        ("animation.current_frame", "Returns the active atlas frame index."),
        ("animation.is_playing", "Returns `true` while sprite animation playback is active."),

        ("particles", "Control ParticleEmitterComponent emission on entities."),
        ("particles.set_enabled", "Turns the particle emitter on `entity` on or off."),
        ("particles.set_rate", "Sets how many particles per second the emitter on `entity` spawns."),
        ("audio", "Play one-shot clips or control AudioSource components on entities."),
        ("audio.play", "Plays an audio asset by GUID string with optional 3D world `position`, `volume`, " +
            "and `pitch`. Returns a sound handle."),
        ("audio.stop", "Stops a one-shot sound handle returned by `audio.play`."),
        ("audio.is_playing", "Returns `true` while a one-shot sound handle is playing."),
        ("audio.set_volume", "Changes the non-negative volume of a playing one-shot sound handle."),
        ("audio.set_pitch", "Changes the positive pitch of a playing one-shot sound handle."),
        ("audio.play_source", "Starts playing the `AudioSourceComponent` attached to `entity`."),
        ("audio.stop_source", "Stops the `AudioSourceComponent` attached to `entity`."),

        ("scene", "Find, inspect, and destroy entities in the active scene."),
        ("scene.find", "Returns the first entity ID matching `name`, or `nil` if not found."),
        ("scene.name", "Returns the name of `entity`, or `nil` if unnamed or missing."),
        ("scene.exists", "Returns `true` if `entity` is still alive in the world."),
        ("scene.destroy", "Queues `entity` (and its children) to be destroyed at the end of `update()`."),
        ("scene.spawn", "Instantiates the prefab asset into the world, optionally overriding the root position " +
            "and rotation (euler degrees), and returns the root entity."),

        ("state", "Read and write shared key-value game state (automatically replicated in multiplayer)."),
        ("state.get", "Returns the value stored under `key` (`number | string | boolean | nil`)."),
        ("state.set", "Stores a `number`, `string`, `boolean`, or `nil` (removes key) in shared state."),

        ("render", "Runtime visual helpers for scene entities."),
        ("render.set_color", "Tints `entity` with a `'#RRGGBB'` hex color string."),

        ("ui", "Immediate-mode HUD drawing (inside `update()`) and ScreenGui component controls."),
        ("ui.color", "Sets the RGBA (0..1) color used by subsequent `ui.text` and `ui.rect` calls."),
        ("ui.text", "Draws HUD text at `(x, y)` with optional font `size` (default 32) and `anchor`."),
        ("ui.rect", "Draws a filled HUD rectangle at `(x, y, width, height)` with optional `anchor`."),
        ("ui.set_text", "Sets the displayed `Text` on an entity with a `GuiElementComponent`."),
        ("ui.get_text", "Returns the current `Text` on a `GuiElementComponent`, or `nil`."),
        ("ui.set_visible", "Shows or hides an entity's `ScreenGuiComponent` or `GuiElementComponent`."),
        ("ui.is_visible", "Returns `true` when the entity's `ScreenGui` or `GuiElement` is enabled/visible."),
        ("ui.set_progress", "Sets a `ProgressBar` `GuiElementComponent`'s progress value clamped to `0..1`."),
        ("ui.set_bg_color", "Sets a `GuiElement`'s `#RRGGBB` background color and optional `opacity` (`0..1`)."),
        ("ui.is_hovered", "Returns `true` while the mouse pointer is inside the resolved `GuiElement` rect."),
        ("ui.is_clicked", "Returns `true` on the frame the left mouse button clicks inside the `GuiElement` rect."),

        ("net", "Multiplayer mode, ownership, per-entity input, and state sync across host migration."),
        ("net.mode", "Returns `\"offline\"`, `\"host\"`, or `\"client\"`."),
        ("net.owner", "Returns the owning peer ID for `entity`, or `nil` if unowned/server-owned."),
        ("net.local_entity", "Returns the entity ID controlled by the local player, or `nil`."),
        ("net.axis", "Reads the named input axis for `entity` (supports remote owners in co-op)."),
        ("net.action_down", "Reads whether `actionName` is held by `entity`'s owner."),
        ("net.action_pressed", "Reads whether `actionName` was pressed by `entity`'s owner."),
        ("net.sync", "Call inside `start()` to replicate value fields on `self` across host migration."),
        ("net.sync_entity", "Call inside `start()` to replicate entity-handle fields on `self` across migration."),

        ("log", "Write structured messages to the Luau Engine Output panel."),
        ("log.info", "Logs an informational message to the editor Output panel."),
        ("log.warn", "Logs a warning message to the editor Output panel."),
        ("log.error", "Logs an error message to the editor Output panel.")
    ];

    public static string BuildJson()
    {
        Dictionary<string, Dictionary<string, string>> payload = new(StringComparer.Ordinal);
        foreach ((string symbol, string doc) in Entries)
        {
            payload[PackagePrefix + symbol] = new Dictionary<string, string>
            {
                ["documentation"] = doc
            };
        }

        return JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }) + "\n";
    }
}
