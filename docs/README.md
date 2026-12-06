# Documentation

Luau Engine is a macOS-first 2D and 3D game engine with a C# runtime, embedded Luau scripting, a Studio-style Avalonia editor, and small-session co-op networking.

## Guides

- [Editor guide](editor-guide.md). Workspace layout, camera controls, transform gizmos, viewport tools, Explorer search, Inspector components, Assets browser, and external IDE setup.
- [Luau scripting API](scripting-api.md). Lifecycle hooks, sandbox limits, default input map, and every runtime namespace (`transform`, `input`, `time`, `physics`, `physics2d`, `audio`, `scene`, `state`, `render`, `ui`, `net`, `log`).
- [Input remapping](input-remapping.md). Project `.inputmap` assets, action and axis editing, validation, and play-mode hot reload.
- [Tilemaps and grid levels](tilemaps.md). Tileset assets, tilemap painting, generated 2D collision, and runtime tile access.
- [Sprite animation](sprite-animation.md). `.spriteanim` atlas clips, fixed-step playback, editor preview, and Luau control.
- [ScreenGui and UI](screengui.md). Visual HUD and menu design in the viewport, 9-point anchoring, 1280x720 scaling, and interactive Luau UI scripts.
- [Shaders and post-processing](shaders-and-postfx.md). Writing custom `.shader` mesh passes, `.post` fullscreen effects, and `.material` files.
- [Scene format](scene-format.md). JSON schema, all serialized component types, and validation rules.
- [Co-op networking](networking.md). Direct encrypted sessions, NAT introducer, host migration, owner authority, and Steam lobbies.

## Reference and architecture

- [Engine design](../DESIGN.md). Original architecture and system boundaries.
- [Architecture stack validation](validation/architecture-stack.md). Native Luau bridge, Metal rendering, physics, audio, and networking smoke checks.
- [Implementation status](implementation-status.md). Current system inventory and invariants.
- [Coin Run sample](../samples/coin-run/README.md). Playable 3D co-op game with physics, triggers, audio, and custom shaders.
- [Sky Hop sample](../samples/sky-hop/README.md). Playable 2D platformer with orthographic camera and 2D physics.
