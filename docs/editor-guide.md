# Editor guide

The Luau Engine editor uses a Studio-style layout built in Avalonia: a top mezzanine bar with play controls and centered ribbon tabs, a single-row ribbon toolbar, a live 3D/2D viewport, Explorer and Properties panels on the right, and an Assets browser plus Output console at the bottom.

## Launching the editor

Run from the repository root with the .NET 8 SDK:

```sh
dotnet run --project src/LuauEngine.Editor -c Release -- samples/coin-run/assets/scenes/main.scene
```

If only a newer .NET runtime is installed (for example .NET 9 or .NET 10), prefix the command with `DOTNET_ROLL_FORWARD=Major`.

Passing a `.scene` path opens that scene immediately and loads its nearest parent `assets/` folder as the active project.

## Top bar and ribbon tabs

The upper-left mezzanine holds menus (`File`, `Edit`, `Scene`, `Network`, `Window`) and the live play cluster (`Play`, `Pause`, `Host`, `Join`). Centered tabs switch the ribbon toolbar:

- **Home.** Select, Move, Scale, and Rotate tools, grid snapping with inline Move/Rotate step fields, object insertion (`Part`, `Sprite`, `Light`, `Camera`, `Empty`), `Script`, `Post FX`, `Duplicate`, `Delete`, `World` space toggle, and `Grid`.
- **Model.** Transform tools plus hierarchy ordering (`Unparent`, `Move Up`, `Move Down`).
- **UI.** ScreenGui creation (`ScreenGui`, `Frame`, `TextLabel`, `TextButton`, `Progress`), a 9-point Anchor quick-align grid, and the `UI Preview` toggle. See [ScreenGui and UI](screengui.md).
- **Script.** Quick `Add Script` and `Add PostFX` actions, `Refresh` assets, and `Clear Log`.
- **Network.** Host, Join, Steam Host, Invite Friends, and Join Steam Lobby. See [Co-op networking](networking.md).
- **View.** Toggles for `Grid`, `Gizmos` (colliders, camera frustums, light rays), `UI Preview`, `World` space, `Scene Cam`, `Focus`, `Reset Cam`, panel visibility (`Explorer`, `Properties`, `Assets/Out`), `Split L/R`, and `Reset Layout`.

## Movable, splittable, and floating panels

All four main editor panels (`Viewport`, `Explorer`, `Properties`, `Output & Assets`) live in a dockable split-tree workspace whose layout persists to `~/.config/luau-engine/dock-layout.json`:

- **Drag to move, split, or tab.** Drag any panel tab header over another panel to drop it onto the Left, Right, Top, or Bottom edge (creating a resizable split) or onto the Center (tabbing panels together). Press `Escape` to cancel a drag.
- **Float in a separate window.** Click the `↗` icon on a panel header (or right-click the header and pick `Float in Window`) to pop `Explorer`, `Properties`, or `Output & Assets` into its own OS window. Click `Dock Back` or close the floating window to return it to the main window.
- **Presets and visibility.** Use the `Window` menu or `View` ribbon to hide/show panels, switch between `Default (Roblox Studio)`, `Explorer Left / Properties Right`, and `Side-by-Side Explorer & Properties`, or `Reset Layout`.

## Right-click context menus

Right-clicking works across the editor:

- **Explorer.** Right-click any object (automatically selects it) for `Insert Object`, `Add Luau Script`, `Add Component...`, `Focus in Viewport`, `Duplicate`, `Delete`, `Unparent`, `Move Up/Down`, `Reset Transform`, `Save as Prefab`, `Copy Name`, `Copy Object ID`, and `Expand/Collapse All`.
- **Viewport.** Right-click without dragging (`< 4px` travel; right-drag still orbits the camera) to open object actions, `Insert Object`, `Tool` selection, and viewport toggles.
- **Properties.** Right-click the `Transform` header to reset Position, Rotation, Scale, or all Transform fields (single undo step) or copy Position; right-click any component card header to `Reset Component` or `Remove Component`.
- **Assets and Output.** Right-click assets or folders for `Open`, `Instantiate in Scene`, `Attach to Selected Object`, `Duplicate`, `Delete`, `Copy Asset ID`, `Copy Relative Path`, `Reveal in Finder`, `Create`, `Import Files...`, and `Refresh`. Right-click the Output list to copy a message, copy all output, or clear the log.
- **Panel headers.** Right-click any dock tab to dock to an edge, switch layout presets, float, hide, or reset the layout.

The upper-right mezzanine provides `Save`, `Undo`, `Redo`, and the live network status chip.

## Viewport navigation and tools

The viewport renders continuously at your display refresh rate with live smoothed FPS and frame-time readouts in the top-right corner.

### Camera controls

| Input | Action |
| --- | --- |
| Right-drag or Alt + Left-drag | Smooth orbit / look |
| Middle-drag or Shift + Right-drag | Pan |
| Scroll wheel | Smooth zoom toward cursor |
| W, A, S, D | Fly forward, left, back, right (hold Shift for 3x speed) |
| Q, E | Fly down, up |
| F | Frame selected object (or entire scene if none selected) |
| Double-click row in Explorer | Select and focus camera on that object |

Click any axis on the 3D **XYZ View Selector** in the top-right corner of the viewport to align the camera to that axis. Clicking the active axis again flips to the opposite side. Dragging on the compass orbits around the camera target.

### Selecting and transforming objects

- **Click** an object in the viewport to select it. **Ctrl + Click** adds or removes objects from a multi-selection (parent and descendant cannot be selected together so children do not move twice).
- **Marquee box-select.** Drag with the left mouse button in Select mode (or on empty viewport space) to draw a selection box and select every object whose center falls inside it. Hold `Ctrl` to add to the current selection.
- **Move, Rotate, and Scale gizmos.** Drag any RGB axis arrow, planar move square, center free-move ball, depth-cued rotation ring, axis scale cube, or center uniform-scale cube. Hover highlights the active handle in gold.
- **Local vs World space.** Click the `Local space` / `World space` button in the bottom-left viewport pill (or `World` in the ribbon) to switch Move and Rotate axes between object-local orientation and world axes. Scale stays in local space.
- **Snapping.** Enable `Snap` in the Home ribbon and enter step values in `Move` (world units, default `0.5`) and `Rotate` (degrees, default `15`).

### Viewport overlay toggles

The top-left viewport pill exposes three quick toggles:

- **Stats.** Shows a play-mode diagnostics panel with measured frame rate and frame time, frame and fixed-step counts, entity/emitter/tilemap counts, active or disabled script counts, and network mode, peer count, or ping.
- **Scene Camera.** Switches between the free editor camera and the scene's first `CameraComponent`.
- **Gizmos.** Toggles wireframe overlays for selected 3D/2D colliders (green), scene camera frustums (cyan), and directional or point light guides (gold).
- **UI.** Shows or hides `ScreenGui` overlays and 2D UI editing handles in Edit mode.

## Explorer

The Explorer panel shows the scene tree under `Main Scene`.

- **Live search filter.** Type in `Filter workspace` to filter by object name, kind, or attached component name. Matching nodes keep their ancestor chain visible. Click `x` to clear the filter.
- **Drag and drop.** Drag a row onto the middle of another row to reparent it, onto the top or bottom edge to reorder siblings, or onto `Main Scene` to make it top-level.
- **Double-click.** Double-clicking any object selects it and focuses the viewport camera on it.

## Inspector and Add Component

Selecting an object displays its Name, Transform (`Position`, `Rotation`, `Scale`), and a card for each attached component. Every edit validates against `SceneValidator` before applying and records an undo step.

Click **`+ Add Component`** at the bottom of the Inspector to open the searchable, categorized component picker covering Rendering, Scripting, Physics, Physics 2D, Audio, Network, and UI. Required companion components attach automatically:

- Adding `Rigidbody` automatically adds `Box Collider` if the object has no 3D collider.
- Adding `Rigidbody 2D` automatically adds `Box Collider 2D` if the object has no 2D collider.
- Adding `Network Player` automatically adds `Network Replication` if missing.

Use the trash icon on any non-Transform component card to remove it.

## Assets browser and external IDE setup

The **Assets** tab in the bottom dock provides a two-pane Unity-style file browser backed directly by the project's `assets/` folder:

- Left pane: expandable folder tree (including empty folders).
- Right pane: icon grid or list view with breadcrumbs, Up button, recursive search, `+ Create` menu (`Folder`, `Luau Script`, `Material`, `Shader`, `Post Effect`, `Input Map`, `Tileset`, `Sprite Animation`), icon size slider, and right-click context menu (`Open`, `Reveal in Finder`, `New ...`).

### Opening scripts and getting Luau IntelliSense

Pick your preferred editor from the **IDE** dropdown in the Assets toolbar (`Auto`, `Cursor`, `VS Code`, `Devin`, `Windsurf`, `Zed`, `Rider`, `Sublime Text`, `Xcode`, or `System Default`). Double-click any `.luau`, `.shader`, `.post`, or `.material` file (or press `Enter` or click `Open`) to open the project workspace and file in your IDE. Double-clicking a `.scene` file opens it in the editor.

### Importing, dragging, and hot-reload

- **Import.** Click `Import` in the Assets toolbar (or drop files from Finder onto the Assets panel) to copy `.obj`, `.gltf`, `.glb`, `.png`, `.wav`, `.luau`, `.material`, `.shader`, `.post` and `.prefab` files into the current folder. Name collisions resolve as `name_1.ext` and so on.
- **Drag onto Explorer nodes.** Dragging an asset onto an Explorer object applies it: a script attaches or retargets a `Luau Script` component, a mesh or material retargets or adds a `Mesh` renderer (material drops default to a cube mesh), a texture retargets or adds a `Sprite`, an audio clip retargets or adds an `Audio Source`, and a `.prefab` instantiates as a child of the drop target. Every drop is one undoable edit.
- **Live hot-reload.** Saving any file under `assets/` in an external editor refreshes the project automatically. Textures, meshes, materials and shaders update in the viewport on the next frame, scripts reload live inside a running play session when the new code compiles (a syntax error keeps the old instance running and logs the problem), and Inspector fields rebuild when a script's `-- @field` declarations change.
- **Material inspector.** Selecting a `.material` file shows a Material Asset card in the Inspector with base color, roughness, metallic, texture and shader fields. `Apply` validates and writes the file, and the viewport picks the change up immediately.
- **Input map inspector.** Selecting a `.inputmap` shows editable action and axis rows. Saving validates strict JSON, and a running play session hot-reloads the bindings.
- **Sprite animation inspector.** Selecting a `.spriteanim` shows atlas settings, editable clip rows, and line-based state machine rows. `Sprite Animator` components preview automatic playback directly in the Edit-mode viewport.
- **Built-in primitive meshes.** The mesh picker in the Inspector offers `Built-in: Cube`, `Sphere`, `Cylinder`, `Capsule` and `Plane` (the `builtin:cube` family of ids). They need no asset files and render with zero warnings.

Whenever a project opens or a script is launched, the editor generates workspace metadata automatically:

- `.luau-engine/luau-engine.d.luau`. Full Luau type declarations for all 12 runtime namespaces plus dynamic string-literal autocomplete for every `Key`, project input action/axis, entity name in the open scene, and project audio clip GUID.
- `.luau-engine/luau-engine.docs.json`. Hover documentation for every engine API function.
- `.luaurc`. Configured for `nonstrict` checking.
- `.vscode/settings.json` and `.vscode/extensions.json`. Wires `JohnnyMorganz.luau-lsp` in standard mode (`luau-lsp.types.roblox = false`) and associates `*.luau` with Luau, `*.shader`/`*.post` with GLSL, and `*.material`/`*.scene` with JSON.
- `.vscode/luau-engine.code-snippets`. Snippets `le-script`, `le-fixed`, `le-trigger`, `le-contact`, `le-raycast`, `le-hud`, `le-button`, `le-anim`, `le-sync`, `le-shader`, and `le-post`.


## Tilemap painting

Add a `Tilemap` component and select that object. In Select mode the bottom-center viewport palette chooses the active tile id with `+` and `−` or switches to **Erase**. Left-click or drag across the grid to paint cells; a full stroke is one undo entry. Painting works on the tilemap plane but does not block Move, Rotate, or Scale gizmos. See [Tilemaps and grid levels](tilemaps.md).

## Prefabs

A prefab is a reusable subtree saved as a `.prefab` JSON file under `assets/`.

- **Save.** Select an object and choose `Save as Prefab` from its Explorer context menu. The whole subtree is written to `assets/prefabs/` with fresh ids assigned on each instantiation.
- **Instantiate.** Double-click a `.prefab` in the Assets browser, use its `Instantiate in Scene` context menu item, or drag it onto an Explorer node to instance it as a child there. Scripts can also spawn prefabs at runtime with `scene.spawn`; see [Scripting API](scripting-api.md).

## Play mode

## Editor settings

Choose **File → Settings...** for persisted editor preferences. Settings save automatically and cover camera orbit/zoom sensitivity, inverted camera Y, snapping defaults and move/rotate/scale steps, asset tile size, asset hot reload, viewport overlays, ScreenGui preview, and play diagnostics. **Reset Defaults** restores the built-in values. Preferences live outside the project so they follow the editor rather than a scene.

Click **Play** to run the scene live in a throwaway copy of the world. Scripts, physics, audio, ScreenGui buttons, and keyboard/mouse input run in the viewport. **Pause** freezes simulation, and **Stop** discards the play world and returns to the exact edited scene without mutating the document.

## Exporting a macOS app

`File` then `Export macOS App...` packs the open project into a double-clickable `<Name>.app` in a folder you choose. The bundle carries the engine runtime, a copy of `assets/`, and a small launcher that boots straight into play mode with no editor chrome. The app name defaults to the project folder name. Exporting requires the scene to live inside the project's `assets/` tree, which is the normal layout.

## Keyboard shortcuts

| Shortcut (macOS) | Action |
| --- | --- |
| Cmd + N | New Scene |
| Cmd + O | Open Scene |
| Cmd + S | Save Scene |
| Shift + Cmd + S | Save Scene As |
| Cmd + Z | Undo (up to 100 steps) |
| Shift + Cmd + Z | Redo |
| Cmd + D | Duplicate selection |
| Delete / Backspace | Delete selection |
| Alt + Up / Alt + Down | Move selected object up or down among siblings |
| F | Focus viewport camera on selection |
| Enter (in Assets) | Open selected folder or file |
