# Instructions for coding agents

This repository is a macOS-first 2D and 3D game engine with a C# runtime, Avalonia editor, embedded Luau scripting, ECS scene model, physics, audio, and small-session co-op networking.

Before editing, run `ael --no-daemon map` for the architecture boundaries, read `Code Graph/Luau Engine.md` and the nodes for every system you touch, then run `ael --no-daemon contract <file>` for each source file before changing it. AEL is mandatory: if the `ael` CLI is unavailable, build it from `https://github.com/nsawill1405/ael` before substantive work. Run `ael --no-daemon check` before finishing. Do not edit `.ael/` or bound tests to silence a failure; treat spec changes as deliberate architecture changes. Update Code Graph nodes in the same change when behavior or architecture moves. If the vault is checked out beside this repo, read `../agent-vault/William/William North.md` and follow it.

## Checks

Run the checks that match the change before finishing:

```bash
ael --no-daemon check
dotnet format LuauEngine.sln --verify-no-changes
dotnet build LuauEngine.sln --configuration Release
dotnet test LuauEngine.sln --configuration Release --no-build
./tools/validate-stack.sh
```

On machines with only a newer .NET runtime installed, run net8.0 executables with `DOTNET_ROLL_FORWARD=Major`.

## Scene document and editor rules

- Undo and redo deserialize scene snapshots and rebuild the scene node tree. Never keep raw `SceneNode` references across undo or redo in tests and tools; re-resolve nodes by object id because ids survive serialization. The view-model tree has no parent pointers, so use `FindParent(root, node)` climbs when a parent is needed.
- Multi-select must refuse a parent and its child together, or the child moves twice.
- Zoom-to-cursor keeps rotation fixed and translates the camera target by the lateral offset between the cursor ray and the anchored world point after zooming.
- Never compute incremental gizmo drag deltas against the object's live moving center or rotating local basis. Freeze the drag-start center, axis, ring basis, axis length, and transform snapshots at pointer press, then apply the total offset from the start.
- Scale gizmo drags normalize cursor travel by the visual handle world length (`1 + totalDelta / dragStartAxisLength`). Do not compound multiplicative deltas every frame.
- Desktop continuous rendering uses `TopLevel.RequestAnimationFrame` gated on `IClassicDesktopStyleApplicationLifetime`. Headless tests must remain deterministic and must not depend on real-time repaint callbacks.
- Editor-only preferences persist outside project assets and load only for the desktop editor. Loading them in headless tests makes tests nondeterministic.
- The component inspector is driven by explicit `ComponentFieldCatalog` entries plus a reflection coverage test. Adding a serialized component touches `SceneSerializer`, `SceneValidator`, `SceneComponent.Describe`, `ComponentCatalog`, `ComponentFieldCatalog`, the describable-component count test, `InspectorTestScene`, and the MCP component view/type-name/scene-view arms.
- Tilemap cell arrays stay outside the generic inspector field catalog because resizing and row-major cell data need invariants the text inspector cannot maintain.
- In headless viewport tests, the top-left overlay pill sits at `(12, 10)`. Start marquee gestures below `y = 60` or they hit the pill instead of the viewport canvas.
- Preserve these headless UI contracts when editing views: `EditorWindowUiTests` expects `InspectorPanel` `TextBox[0]` to be Name and `TextBox[1]` PositionX, `BottomDock` to be the single `TabControl` in `MainWindow` (used by Assets-panel tests), `HierarchyFilter` before the explorer `TreeView`, no Explorer node named "Editor Camera", and no `SelectionMarquee` when idle.

## ScreenGui, tilemaps, and animation rules

- `ScreenGuiLayout` in `LuauEngine.Rendering` is the single source of truth for resolving ScreenGui and GUI element rectangles in framebuffer pixels. GPU overlays, editor drag/resize gizmos, and runtime Luau hit tests must all use it so edit-mode bounds and play-mode hitboxes match.
- ScreenGui inverse layout needs a real inverse of `ComputeRect` in `ComputeReferencePosition`. Apply it to the whole desired rect during resize so opposite edges stay fixed for center and right or bottom anchors.
- Sprite atlas rows are authored top-to-bottom while Metal texture v runs bottom-to-top. Convert animation and tilemap source rectangles with `v = 1 - ((top + frameHeight) / textureHeight)`.
- Tilemap painting converts the pointer ray into tilemap-local space with the inverse object world matrix before dividing by cell size. World-space hits paint the wrong cells on rotated or scaled maps.
- Runtime animation state (`ActiveClip`, `ActiveClipTime`, `ActiveFrame`, `RuntimePlaying`) is not serialized scene ownership. Keep it `JsonIgnore`, initialize it in `SpriteAnimationSystem`, and exclude it from inspector field coverage. Serialized `InitialClip` is only the edit-time starting point.
- Wrap looping clip playback by the clip duration, not only by the computed frame index. Unbounded time loses floating-point precision in long play sessions.
- Evaluate sprite animation state-machine transitions even when the active non-looping clip has stopped; otherwise the reserved `finished` parameter can never move the animator onward.
- Input release APIs need the same fixed-step edge treatment as press APIs. Use `WasReleasedSinceLastFixedStep` during `fixed_update`, or taps between fixed steps are invisible to gameplay scripts.
- Expose one-shot sounds to Luau as opaque increasing script handles mapped to generationed `SoundHandle` values. Raw voice slots let stale script handles control recycled voices.

## Rendering rules

- Headless editor captures can show layout chrome without scene pixels because the GPU renderer is skipped headless. Verify editor drags through math and view-model tests. For renderer verification, use `RenderedFrame.RgbaPixels` with `SceneSerializer.Deserialize`, `AssetDatabase`, `SceneRenderExtractor.Extract`, and `SceneRenderer.Render`, then write the pixels as a PNG.
- Author shaders are fragment bodies with a `shader_main` entry. The assembled shader must keep helper functions prototyped before `main` and defined after it: spirv-cross numbers Metal texture slots by first appearance in the SPIR-V module, and helper bodies otherwise emit ahead of `main` and take the wrong slots.
- Post-processing renders the scene into a sampleable color texture, ping-pongs fullscreen-triangle passes through same-format targets, composites the final texture, and reads back whichever texture holds the finished frame. Keep pass shaders simple so binding order stays correct.
- Fullscreen UV conversion is `uv.y = 0.5 - ndc.y * 0.5`; NDC y points up while texture v points down.
- Separable Gaussian bloom weights are center `0.227027`, +/-1.3846 texels at `0.316216`, and +/-3.2308 texels at `0.070270`; sampling between texels lets linear filtering do half the work.
- Depth-only framebuffers and depth-texture sampling work on Metal once resource bindings are correct. Do not redesign around a rendering conclusion while two independent bugs may be active.

## Scripting and tooling rules

- Launching VS Code, Cursor, Windsurf, or another Electron IDE from a process started inside an Electron IDE shell silently fails when `ELECTRON_RUN_AS_NODE=1` and `VSCODE_*` variables are inherited. Strip `ELECTRON_*` and `VSCODE_*` from `ProcessStartInfo.Environment` before spawning external IDEs or `/usr/bin/open`.
- Non-Roblox `luau-lsp` setup uses `luau-lsp.platform.type = "standard"`, `luau-lsp.types.roblox = false`, and `luau-lsp.sourcemap.enabled = false`. Definition files are a JSON object mapping package names to `.d.luau` paths; documentation files are an array of `.docs.json` paths.
- In the script system, physics calls inside `start()` run before the physics system's first sync. Scripts that raycast or push bodies should do so in the first `fixed_update` behind a once guard.
- A raycast whose origin sits inside the entity's own collider hits that collider first. Offset test ray origins sideways.
- Pass serializer options explicitly to both `System.Text.Json` serialization and deserialization. Passing them only to serialization makes camelCase preference files silently reset to defaults.
