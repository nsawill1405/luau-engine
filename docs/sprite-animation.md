# Sprite animation

Sprite animation uses a strict `.spriteanim` asset plus a `Sprite Animator` scene component. It is designed for sprite-sheet animation: named clips, explicit frame order, fixed-step deterministic playback, editor preview, and Luau control.

## Sprite animation asset

```json
{
  "formatVersion": 1,
  "texture": "d0c2d864-48cd-4c07-b83f-b60b8457a7a4",
  "frameWidth": 16,
  "frameHeight": 16,
  "spacing": 0,
  "margin": 0,
  "clips": [
    { "name": "idle", "frames": [0], "framesPerSecond": 4, "loop": true },
    { "name": "run", "frames": [2, 3, 4, 5], "framesPerSecond": 10, "loop": true },
    { "name": "attack", "frames": [6, 7], "framesPerSecond": 8, "loop": false }
  ],
  "states": [
    { "name": "idle", "clip": "idle", "speed": 1 },
    { "name": "run", "clip": "run", "speed": 1 },
    { "name": "attack", "clip": "attack", "speed": 1 }
  ],
  "transitions": [
    { "from": "idle", "to": "run", "parameter": "speed", "condition": "greater", "value": 0.1 },
    { "from": "run", "to": "idle", "parameter": "speed", "condition": "less", "value": 0.1 },
    { "from": "attack", "to": "idle", "parameter": "finished", "condition": "equal", "value": 1 }
  ]
}
```

Frame indices count atlas cells left-to-right, top-to-bottom from zero. `spacing` is the pixel gap between frames and `margin` is the border before the first frame. Unknown fields, duplicate clip names, empty clips, negative frames, and non-positive frame rates fail the asset import. `states` and `transitions` are optional. Omit both for plain clip playback.

## State machines

A state names one clip and a positive playback speed multiplier. Transitions are checked in file order once per fixed step while that state is active. `from` may be a state name or `*` for any state. Conditions are `greater`, `less`, `equal`, and `notEqual`, with equality using a small epsilon. Transition parameters are numeric and default to `0` until a script sets them.

The reserved `finished` parameter is managed by the engine. It is `0` while a state or manually played clip is running and becomes `1` when a non-looping clip reaches its final frame. Use it for attack, jump, or interaction states that should return to another state.

`Initial clip` on the component first tries to match a state name. If it matches no state, it falls back to a clip name for older assets. Empty uses the first state when states exist, otherwise the first clip.

## Editing clips

Create a file with `+ Create` then **Sprite Animation**, select it in Assets, and edit it in the Inspector. The card exposes the texture GUID, frame dimensions, spacing, margin, and a row per clip. Clip frames are comma-separated integers such as `0, 1, 2`. States use one line each as `name | clip | speed`. Transitions use `from | to | parameter | condition | value`. **Save Sprite Animation** validates and writes canonical JSON while preserving the editor contents when validation fails.

## Sprite Animator component

Add **Sprite Animator** through `+ Add Component`. Fields are:

- `Animation`: the `.spriteanim` asset GUID
- `Initial clip`: the clip used when play starts; empty uses the first clip in the asset
- `Auto play`: starts playback automatically
- `Speed`: non-negative playback multiplier
- `Sorting order`: 2D draw ordering

An object cannot have both `Sprite Renderer` and `Sprite Animator`; the animator renders the current frame itself. In Edit mode the viewport previews automatic playback in real time. In Play mode playback advances on the fixed timestep, so replaying the same inputs produces the same frames.

Non-looping clips stop on their final frame. Looping clips wrap their clip time rather than accumulating unbounded time.

## Luau API

```luau
animation.play(self.entity, "run")

if input.action_pressed("jump") then
	animation.play(self.entity, "jump")
end

if not animation.is_playing(self.entity) then
	animation.play(self.entity, "idle")
end
```

Available functions:

- `animation.play(entity, clipName)`
- `animation.pause(entity)`
- `animation.resume(entity)`
- `animation.stop(entity)` (pauses and returns to the first frame)
- `animation.set_speed(entity, speed)`
- `animation.set_state(entity, stateName)`
- `animation.current_state(entity) -> string`
- `animation.set_parameter(entity, parameterName, value)`
- `animation.get_parameter(entity, parameterName) -> number`
- `animation.current_clip(entity) -> string`
- `animation.current_frame(entity) -> number`
- `animation.is_playing(entity) -> boolean`

`animation.play` errors cleanly when the entity has no animator, the asset cannot load, or the clip does not exist.

## Finished callback

A script on the animated entity can implement `on_animation_finished`. It runs before `fixed_update` on the fixed step when a non-looping clip completes:

```luau
function Script:on_animation_finished()
	log.info("finished " .. animation.current_clip(self.entity))
end
```

The callback runs before automatic `finished` transitions move to the next state, so `animation.current_clip` still names the clip that completed.
