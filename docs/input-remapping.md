# Input remapping

A project can replace the built-in input map with exactly one `.inputmap` asset anywhere under `assets/`. The asset is strict JSON: unknown fields, duplicate names, empty actions, unknown keys, and malformed bindings fail the import instead of silently falling back.

## Shape

```json
{
  "formatVersion": 1,
  "actions": [
    { "name": "jump", "bindings": ["Space", "MouseRight"] }
  ],
  "axes": [
    {
      "name": "move",
      "negativeX": ["A", "Left"],
      "positiveX": ["D", "Right"],
      "negativeY": ["S", "Down"],
      "positiveY": ["W", "Up"]
    }
  ]
}
```

Actions are digital inputs read with `input.action_down` and `input.action_pressed`. Axes are directional inputs read with `input.axis`; opposite directions cancel and diagonals are normalized. Binding names are keyboard key names such as `Space`, `A`, `LeftShift`, or mouse names `MouseLeft`, `MouseRight`, `MouseMiddle`, `MouseBack`, and `MouseForward`.

## Editing bindings

Use `+ Create` in the Assets browser and choose **Input Map**, then select the `.inputmap` file. The Inspector shows action rows with comma-separated bindings and axis rows for each direction. **Save Input Map** validates and writes canonical JSON; invalid rows stay in the editor and show the exact validation error. **Reset Defaults** restores the built-in map in the editor before saving.

A project may contain zero or one `.inputmap`. With zero, play mode uses `InputMap.Default`. With more than one, play mode refuses to guess and reports the conflicting paths.

Saving the `.inputmap` while play mode is running hot-reloads it. Scripts do not change: they keep calling `input.axis("move")` or `input.action_down("jump")`, and the project asset decides which physical keys those names mean.
