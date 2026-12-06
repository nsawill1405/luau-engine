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
    { "name": "jump", "frames": [6, 7], "framesPerSecond": 8, "loop": false }
  ]
}
```

Frame indices count atlas cells left-to-right, top-to-bottom from zero. `spacing` is the pixel gap between frames and `margin` is the border before the first frame. Unknown fields, duplicate clip names, empty clips, negative frames, and non-positive frame rates fail the asset import.

## Editing clips

Create a file with `+ Create` then **Sprite Animation**, select it in Assets, and edit it in the Inspector. The card exposes the texture GUID, frame dimensions, spacing, margin, and a row per clip. Clip frames are comma-separated integers such as `0, 1, 2`. **Save Sprite Animation** validates and writes canonical JSON while preserving the editor contents when validation fails.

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
- `animation.current_clip(entity) -> string`
- `animation.current_frame(entity) -> number`
- `animation.is_playing(entity) -> boolean`

`animation.play` errors cleanly when the entity has no animator, the asset cannot load, or the clip does not exist.
