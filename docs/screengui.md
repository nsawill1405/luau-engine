# ScreenGui and UI

Luau Engine supports two ways to build on-screen interfaces:

1. **Visual ScreenGui components** (`ScreenGuiComponent` and `GuiElementComponent`). Placed in the scene tree, positioned and resized directly in the editor viewport, saved in `.scene` JSON, and controlled from Luau scripts.
2. **Immediate-mode HUD calls** (`ui.color`, `ui.rect`, `ui.text`). Drawn every frame inside `update()` for quick debug counters or custom procedural overlays.

Both share the same 1280x720 reference coordinate system and render in both Edit mode (when UI Preview is on), Play mode, `RenderScene`, and `RunScene`. When both are present during Play mode, immediate-mode `ui.rect` / `ui.text` calls draw on top of `ScreenGui` elements.

## Building UI in the editor

Switch to the **UI** tab in the top ribbon (or use the `Scene` menu):

- **ScreenGui.** Inserts a root `ScreenGui` layer container (`DisplayOrder`, `Enabled`, `ReferenceWidth`, `ReferenceHeight`). Higher `DisplayOrder` renders on top of lower layers.
- **Frame.** Inserts a rectangular panel (`280x160`, centered).
- **TextLabel.** Inserts a transparent text element (`Label`, top-left).
- **TextButton.** Inserts a styled clickable button (`Button`, centered).
- **Progress.** Inserts a progress bar with a fill color and `0..1` `Progress` value.

If no `ScreenGui` exists in the scene when you click `Frame`, `TextLabel`, `TextButton`, or `Progress`, the editor creates one automatically and nests the new widget inside it. If a `ScreenGui` or `GuiElement` is already selected, the new widget is created as its child.

### Nesting and layout

Child `GuiElement` objects lay out relative to their parent `GuiElement`'s resolved rectangle rather than the full screen. Hiding a `ScreenGui` (`Enabled = false`) or a parent `GuiElement` (`Visible = false`) hides all of its descendants.

### 9-point anchoring and scaling

Every `GuiElement` has an `Anchor` (`TopLeft`, `Top`, `TopRight`, `Left`, `Center`, `Right`, `BottomLeft`, `Bottom`, `BottomRight`), a `Position` offset in reference pixels, and a `Size` in reference pixels.

- Scale is derived from `viewportHeight / ReferenceHeight` (default reference height is `720`). Aspect ratio stays consistent on ultrawide and narrow windows.
- `Position` offsets inward from the anchor edge: positive X moves right on left/center anchors and left on right anchors; positive Y moves down on top/middle anchors and up on bottom anchors.
- Use the 3x3 **Anchor** grid in the **UI** ribbon (`TL`, `T`, `TR`, `L`, `C`, `R`, `BL`, `B`, `BR`) to change the selected widget's anchor in one click.

### Direct viewport editing

While **UI Preview** is enabled in Edit mode:

- Click any visible `GuiElement` in the viewport to select it.
- Drag inside the selected element to move its `Position`.
- Drag any of the 8 square resize handles (corners and edges) to adjust its `Size`.
- Enable `Snap` in the ribbon to snap moves and resizes to 8px reference increments.
- A dashed gold line shows the active anchor point, and a floating readout shows `Anchor (X, Y) WxH`.

Every viewport move, resize, anchor change, and property edit supports full Undo and Redo.

## Controlling ScreenGui from Luau scripts

Attach a `ScriptComponent` to a `GuiElement` (or any controller object that finds UI entities with `scene.find("Name")`) and call the `ui.*` ScreenGui functions:

```luau
local menu: ScriptComponent = {}

function menu:start()
	self.playButton = scene.find("PlayButton")
	self.healthBar = scene.find("HealthBar")
	self.scoreLabel = scene.find("ScoreLabel")
	self.panel = scene.find("PausePanel")
end

function menu:update(dt: number)
	-- hover highlight and click handling
	if self.playButton then
		local hovered = ui.is_hovered(self.playButton)
		ui.set_bg_color(self.playButton, if hovered then "#1D8CFF" else "#0077FF")
		if ui.is_clicked(self.playButton) then
			ui.set_visible(self.panel, false)
		end
	end

	-- live health bar and score text
	local hp = state.get("hp") or 1.0
	if self.healthBar then
		ui.set_progress(self.healthBar, hp)
	end

	local score = state.get("score") or 0
	if self.scoreLabel then
		ui.set_text(self.scoreLabel, "Score: " .. tostring(score))
	end
end

return menu
```

### Runtime ScreenGui functions

| Function | Behavior |
| --- | --- |
| `ui.set_text(entity, text)` | Updates `GuiElementComponent.Text`. |
| `ui.get_text(entity)` | Returns `Text` as a string, or `nil` if the entity has no `GuiElementComponent`. |
| `ui.set_visible(entity, visible)` | Sets `GuiElementComponent.Visible` or `ScreenGuiComponent.Enabled`. |
| `ui.is_visible(entity)` | Returns `true` if the element is visible (or the `ScreenGui` is enabled). |
| `ui.set_progress(entity, value)` | Clamps `value` to `0..1` and updates `GuiElementComponent.Progress`. |
| `ui.set_bg_color(entity, hexColor, opacity?)` | Updates `BackgroundColor` (`#RRGGBB`) and optional `BackgroundOpacity` (`0..1`). |
| `ui.is_hovered(entity)` | Returns `true` when the mouse pointer is inside the element's resolved pixel rect. |
| `ui.is_clicked(entity)` | Returns `true` on the frame the left mouse button clicks inside the element's rect. |

## Component fields reference

### `screenGui`

- `enabled` (`bool`, default `true`)
- `displayOrder` (`int`, default `0`)
- `referenceWidth` (`number`, default `1280`, must be positive)
- `referenceHeight` (`number`, default `720`, must be positive)

### `guiElement`

- `kind`: `"frame"`, `"textLabel"`, `"textButton"`, or `"progressBar"`
- `anchor`: `"topLeft"`, `"top"`, `"topRight"`, `"left"`, `"center"`, `"right"`, `"bottomLeft"`, `"bottom"`, `"bottomRight"`
- `position`: `{ "x": 24, "y": 24 }` in reference pixels
- `size`: `{ "x": 220, "y": 64 }` in reference pixels
- `visible` (`bool`, default `true`)
- `zIndex` (`int`, default `0`)
- `backgroundColor` (`#RRGGBB`, default `"#1E222B"`)
- `backgroundOpacity` (`0..1`, default `0.85`)
- `borderColor` (`#RRGGBB`, default `"#3A4254"`)
- `borderThickness` (`0..64`, default `1`)
- `text` (`string`, default `""`)
- `textColor` (`#RRGGBB`, default `"#FFFFFF"`)
- `fontSize` (`1..256`, default `24`)
- `progress` (`0..1`, default `1`)
- `fillColor` (`#RRGGBB`, default `"#2ECC71"`)
