<div align="center">

<img src="https://capsule-render.vercel.app/api?type=waving&color=0:17202a,50:214361,100:4b79a1&height=170&section=header&text=Luau%20Engine&fontSize=52&fontColor=ffffff&fontAlignY=36&desc=A%20scriptable%202D%20and%203D%20engine%20for%20small%20co-op%20games.&descAlignY=58&descSize=16" alt="Luau Engine" width="100%" />

<p>
  <img src="https://img.shields.io/badge/C%23-512BD4?style=for-the-badge&logo=csharp&logoColor=white" alt="C#" />
  <img src="https://img.shields.io/badge/.NET-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt=".NET" />
  <img src="https://img.shields.io/badge/Luau-1f6f8b?style=for-the-badge" alt="Luau" />
  <img src="https://img.shields.io/badge/Avalonia-8b44ac?style=for-the-badge" alt="Avalonia" />
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-214361?style=for-the-badge" alt="License" /></a>
</p>

</div>

**A small engine for making games together.** Luau Engine is a macOS-first 2D and 3D game engine built around a C# runtime, real Luau scripting, an Avalonia visual editor, ECS architecture, and authoritative small-session co-op networking.

The goal is a practical engine, not a Roblox clone. It should feel quick and approachable like Roblox, while keeping the explicit scenes, prefabs, components, lifecycle methods, and ownership rules that make Unity projects easier to reason about.

![Luau Engine editor editing Coin Run](docs/media/editor-shell.png)

*The editor running the Coin Run sample: viewport, Explorer, Properties, and Assets in one workspace.*

![Coin Run playing inside the editor viewport](docs/media/coin-run-play-mode.png)

*Play mode running the same scene in the editor viewport, with scripts, physics, rendering, and input active.*

## Status

The Avalonia editor uses a Studio-style layout with a top mezzanine bar, ribbon tabs (`Home`, `Model`, `UI`, `Script`, `Network`, `View`), continuous VSync viewport rendering, smooth camera controls, interactive 3D Move/Rotate/Scale gizmos (Local and World space), marquee box-select, collider/camera/light wireframes, live Explorer filtering, a searchable `+ Add Component` picker, a two-pane Assets file browser with external IDE launching and `luau-lsp` IntelliSense, and visual ScreenGui tools.

The runtime and rendering stack (`LuauEngine.Runtime`, `LuauEngine.Rendering`, `LuauEngine.Scripting`, `LuauEngine.Physics`, `LuauEngine.Audio`, `LuauEngine.Networking`, `LuauEngine.Networking.Steam`, `LuauEngine.Gameplay`) supports lit 3D meshes with directional sun shadows, custom `.shader` and `.post` GLSL effects, 2D sprites and orthographic cameras, ScreenGui and immediate-mode HUD rendering, 3D BepuPhysics and deterministic 2D physics, OpenAL Soft spatial audio, sandboxed Luau 0.749 scripting, and encrypted co-op multiplayer with host migration and Steam lobbies.

## Documentation

Start at [docs/README.md](docs/README.md):

- [Editor guide](docs/editor-guide.md) (controls, gizmos, Assets browser, IDE IntelliSense, shortcuts)
- [Luau scripting API](docs/scripting-api.md) (lifecycle callbacks and all 12 runtime namespaces)
- [ScreenGui and UI](docs/screengui.md) (visual UI design in the viewport and Luau button/HUD controls)
- [Shaders and post-processing](docs/shaders-and-postfx.md) (`.material`, `.shader`, and `.post` authoring)
- [Scene format](docs/scene-format.md) (JSON schema, all 23 components, validation rules)
- [Co-op networking](docs/networking.md) (direct encrypted sessions, NAT introducer, Steam lobbies)
- [Engine design](DESIGN.md) and [architecture stack validation](docs/validation/architecture-stack.md)

## Run locally

Requires the .NET 8 SDK.

```sh
dotnet restore
dotnet run --project src/LuauEngine.Editor/LuauEngine.Editor.csproj
```

Run the tests:

```sh
dotnet test
```

Validate the native scripting, rendering, networking, physics, audio, and simulation stack. This also requires CMake and a C++ compiler:

```sh
./tools/validate-stack.sh
```

## Play a scene in the editor

Press Play in the editor workspace to run the open scene live in the viewport: scripts, physics, audio and keyboard input all run. Pause freezes the simulation and Stop discards it, returning to the exact scene being edited. Play mode never mutates the document. Editing, undo and save are disabled while the scene is playing.

## Render a scene to a PNG

`tools/LuauEngine.RenderScene` renders a `.scene` file offscreen and writes a PNG without opening a window. Assets resolve from `--project`, or from the nearest folder above the scene that has an `assets/` directory. Objects with missing assets draw as placeholders and are listed as warnings. The scene's first camera is used unless you pass `--editor-camera`, which draws the editor viewport's default view instead.

```sh
dotnet run --project tools/LuauEngine.RenderScene -c Release -- \
  --scene samples/starter/assets/scenes/main.scene --project samples/starter \
  --out artifacts/render/starter.png [--width 1280 --height 720] [--grid] [--editor-camera]
```

## Scripting

Scenes carry behaviour in Luau scripts. Add a `script` component pointing at a `.luau` asset, and the script system runs lifecycle methods on one instance per entity: `start`, `update(dt)`, `fixed_update(dt)`, `destroy`, and physics callbacks such as `on_contact_began(other)`. Scripts use engine namespaces like `transform`, `input`, `time`, `physics`, `audio`, `scene`, `state`, `render`, `tilemap`, `animation` and `log`:

```lua
local Player = { speed = 6 }

function Player:update(dt)
	local move = input.axis("move")
	transform.translate(self.entity, vector.create(move.x, 0, move.y) * (self.speed * dt))
end

return Player
```

Scripts are sandboxed: no file or process access, a 50 ms per-call budget, and errors disable only the broken instance. Everything it prints or logs lands in the host's script log with the asset path and entity name.

## Run a scene headlessly

`tools/LuauEngine.RunScene` loads a scene, runs it through the game loop with physics and silent audio for a fixed number of frames, and prints a JSON summary with frame and fixed-step counts, object positions, failed systems and warnings. `--input` replays a JSON list of events. Each event has a `frame` and exactly one of `{ "key": "Space", "down": true }`, `{ "mouse": "left", "down": true }` (left, right or middle), `{ "move": [x, y] }` in pixels from the top-left of the `--width` by `--height` screen, or `{ "wheel": 1 }`. Unknown or extra fields are rejected. Script log entries carry the frame and fixed step they were written in. `--out` renders the last frame to a PNG. It exits with 1 if any system failed during the run.

```sh
dotnet run --project tools/LuauEngine.RunScene -c Release -- \
  --scene samples/starter/assets/scenes/main.scene --project samples/starter \
  --frames 60 [--fps 60] [--input taps.json] [--out artifacts/run/starter.png] [--width 1280 --height 720]
```

## MCP server

`tools/LuauEngine.Mcp` is a stdio [MCP](https://modelcontextprotocol.io) server for inspecting and editing scenes from an MCP client, and for seeing the editor without opening a window. It renders the real editor with Avalonia's headless platform, so nothing appears on screen.

`.devin/mcp_config.json` registers it as `luau-engine`. Any other MCP client can run it with `bash tools/run-mcp.sh`. The script builds the server in Release and uses the repository root as the workspace. Every path is relative to that root, and paths that leave it are rejected.

| Tool | What it does |
| --- | --- |
| `list_scenes` | Lists `.scene` files, skipping `bin`, `obj`, `.git` and `artifacts`. |
| `read_scene` | Returns objects in document order with ids, parents and component fields. |
| `validate_scene` | Parses and validates a scene file and returns the error if there is one. |
| `create_scene` | Creates an empty scene or one with the editor's starter objects. |
| `add_object` | Adds an `empty`, `camera`, `light`, `mesh` or `sprite` object. |
| `remove_object` | Removes an object and its descendants. |
| `rename_object` | Renames an object. |
| `set_transform` | Sets position, rotation in degrees, or scale. |
| `add_component` | Adds a `camera`, `light`, `mesh`, `sprite`, `script`, `network_replication`, `rigidbody`, `box_collider`, `sphere_collider`, `capsule_collider`, `rigidbody_2d`, `box_collider_2d`, `circle_collider_2d`, `audio_source` or `audio_listener` component. |
| `render_editor` | Renders the editor to a PNG, optionally with a scene open, and returns the image. |
| `render_scene` | Renders a scene through the engine renderer to a PNG and returns the image, backend, render time and placeholder warnings. |
| `run_scene` | Runs a scene headlessly for a number of frames with physics, silent audio and an optional input script, then returns frame counts, object positions, failed systems and warnings, plus the final frame as a PNG when `outputPath` is given. |
| `list_assets` | Refreshes and lists assets under the workspace `assets/` folder. |
| `refresh_assets` | Creates missing meta files and returns added, moved, orphaned, conflicting, and invalid assets. |

Each edit loads the file with `SceneSerializer`, changes it, and saves it again, so invalid scenes are never written. `python3 tools/mcp-smoke.py` runs a short session against the server.


## Sample projects

`samples/starter` is a small asset project. It has the starter scene, a player movement Luau script, a cube mesh, a material, and the sidecar `.meta` files that keep asset ids stable. Open `samples/starter/assets/scenes/main.scene` in the editor to see the Assets panel use the real project database.

`samples/sky-hop` is a playable 2D platformer: hop up a staircase of platforms, collect six gems and reach the flag. It uses 2D physics, sprite rendering, an orthographic camera and a headless playtest. See [samples/sky-hop/README.md](samples/sky-hop/README.md).

`samples/coin-run` is a playable 3D game: move a box with WASD, jump with Space, and collect eight coins to win. It uses physics, triggers, Luau scripts, shared state and audio, and ships a RunScene playtest that wins headlessly. See [samples/coin-run/README.md](samples/coin-run/README.md).

## Direction

- C# and modern .NET for the engine core.
- Real Luau embedded for game scripting.
- Avalonia for a Studio-like visual editor.
- Custom ECS underneath an editor-friendly scene tree.
- Shared 2D and 3D rendering rather than two separate engines.
- macOS first, with platform abstraction kept narrow enough for later ports.
- Small-session online co-op designed into the runtime from the start.
- Proven libraries for platform integration, physics, audio, rendering, and networking where they do not compromise the engine architecture.

## Steam co-op

The Network menu can host a session in a friends-only Steam lobby, open the Steam invite overlay, and join a lobby by id. Steam relays and encrypts the traffic, so there are no join codes or ports to share. Run the editor with the Steam client open. The editor uses Valve's Spacewar test app (480) unless `LUAU_ENGINE_STEAM_APP_ID` names another app, and Steam starts only when you first pick a Steam item. See [docs/networking.md](docs/networking.md#steam-co-op) for the steps to play with a friend.

`tools/LuauEngine.SteamSmoke` checks the real Steam client by hand. It starts Steam, prints your persona name, creates a private lobby with a P2P listen socket, leaves, and exits with 0 or 1. Friends can see the lobby while it runs, so it is not part of any automated check.

## Third-party libraries

Steam support uses [Steamworks.NET.AnyCPU](https://github.com/Akarinnnnn/Steamworks.NET.AnyCPU) 2026.165.2, licensed under the MIT License. It ships Valve's `libsteam_api` native library.

## Bundled font

Text rendering uses the Inter font (regular weight), licensed under the SIL Open Font License 1.1; the licence text ships next to the font at `src/LuauEngine.Rendering/Text/Inter-OFL.txt`.

## License

[MIT](LICENSE)
