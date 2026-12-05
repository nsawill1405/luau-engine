---
title: Engine MCP Server
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Engine MCP Server

`tools/LuauEngine.Mcp` is a stdio MCP server built on `ModelContextProtocol` 2.4.0 and `Microsoft.Extensions.Hosting`. `tools/run-mcp.sh` builds it in Release, sends build output to stderr, and starts it with `--root` set to the repository. `.devin/mcp_config.json` registers it. Stdout carries only the protocol: `Program.cs` points `Console.Out` at stderr and logs to stderr.

- `WorkspaceRoot` resolves every path argument against the root and rejects paths that leave it. Scene paths must end in `.scene` and render output in `.png`.
- Tools are static classes split by job: `SceneQueryTools` (list, read, validate), `SceneFileTools` (create), `SceneObjectTools` (add, remove, rename), `SceneComponentTools` (transform, components), `AssetTools`, `EditorRenderTools`, `SceneRenderTools`, and `RunSceneTools`.
- `AssetTools` treats the workspace root as the project root. `list_assets` refreshes and returns asset records, `refresh_assets` returns the full refresh result, and a missing `assets/` directory is a clear tool error.
- Every edit goes through `SceneFileStore`, which loads with `SceneSerializer.Deserialize` and saves with `SceneSerializer.Serialize`, so validation always runs. Failures surface as `McpException` tool errors.
- Kinds and components come from `SceneNodeKinds` and `StarterSceneFactory` in Editor.Core, so objects match what the editor creates. `SceneViewBuilder` maps components to typed view records for `read_scene`. `PhysicsViewBuilder` handles rigidbody (including `freezeRotation`) and collider views, `Physics2DViewBuilder` handles the 2D ones (`rigidbody2d`, `boxCollider2d`, `circleCollider2d`, with `offset` and `size` as two-element arrays), and `AudioViewBuilder` handles audio source views. Camera views include `projection` and `orthographicSize`. `add_component` accepts `rigidbody_2d`, `box_collider_2d`, and `circle_collider_2d`.

`src/LuauEngine.Editor.Headless` renders the real `MainWindow`. `EditorSnapshotRenderer` owns one `HeadlessUnitTestSession` per process (Skia drawing, headless windowing). `EditorWindowCapture` builds the window with a `FixedPathSceneFileDialog`, runs the view model's Open command, captures the frame and saves a PNG. It returns the title, entity count and recent console messages, so open errors show up. The viewport skips its GPU renderer in headless sessions, so `render_editor` shows the editor chrome without a scene frame. `render_scene` covers the scene itself: `SceneRenderTools` checks every argument first, then calls `SceneImageExporter`, the same path as the render CLI, and returns the PNG with the backend, render time and placeholder warnings. `run_scene` checks the scene path, frame count (1 to 100000), input script path and `.png` output first, then calls `SceneRunner` from `tools/LuauEngine.RunScene` (see [[Game Loop and Input]]) and returns the JSON summary (including `scriptLogs` and `scriptErrors` when scripts run; see [[Script System]]), plus the final frame when an output path is given.

The editor tests use the same app builder through `[AvaloniaFact]`. They share one non-parallel collection, because Avalonia's services are process-wide statics.

## Links

- Reads and writes the [[Scene ECS Model]] through `SceneSerializer`.
- Renders the [[Editor Shell]] headlessly and reuses its [[Scene Document Model]] helpers.
- Renders scenes offscreen through [[Rendering]].
