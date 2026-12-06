---
title: Rendering
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Rendering

`LuauEngine.Rendering` draws scenes offscreen and reads the frame back as RGBA.

Convention: left-handed world, Y up, +Z forward, +X right; rotation applies Z, then X, then Y.
 Veldrid 4.9.0 stays inside the assembly: Metal on macOS, Vulkan elsewhere, depth 0..1 and clip-space Y up. Every public type is engine-owned.

## Public API

- `RenderCamera(View, Projection, Position)` with `Perspective`, `Orthographic` and `LookAt`. Cameras look down local +Z with +Y up and use the left-handed `CreateLookAtLeftHanded` and projection helpers, so world +X is screen right.
- `RenderItem` (mesh key and `MeshData`, world matrix, base colour, optional texture key and `TextureData`), `RenderSprite` (texture, world matrix, sorting order, size in world units), `RenderLights` (ambient, one `DirectionalLight`, up to four `PointLight`s) and `RenderFrameRequest`, which also carries `Warnings` and `DrawGrid`.
- `SceneRenderer(width, height)` with `Resize` and `Render(request)` returning `RenderedFrame`. A device it cannot create surfaces as `RendererUnavailableException`.
- `BuiltInMeshes.Cube` (24 vertices, 36 indices) and `Quad`, whose triangles follow the right-hand rule around their normals like the OBJ importer's output (the importer mirrors X and reverses winding, which keeps this). The left-handed view shows those as clockwise, so the `lit` pipeline treats clockwise faces as front.
- `SceneRenderExtractor.Extract(world, assets, overrideCamera, width, height, drawGrid)` reads a running `EcsWorld`. The document overload builds a world with `SceneWorldFactory.CreateUnvalidatedWorld` and calls it, so documents and running games share one path. Both are pure CPU and covered by xUnit.
- Overlay: `RenderFrameRequest.Overlay` (a `RenderOverlay` of `OverlayRect` and `OverlayText` elements in draw order) draws shapes and text on top of everything in final framebuffer pixels, origin top-left, +y down. Text is baked from the bundled Inter-Regular.ttf (OFL, licence in `Text/Inter-OFL.txt`) with StbTrueTypeSharp 1.26.13: printable ASCII 32-126, unknown characters become '?', '\n' breaks lines, one atlas per integer pixel size (clamped 8-160) cached in `FontAtlas`. `TextLayout` measures and lays out glyph quads in pure CPU.
- `SceneImageExporter.Export(SceneRenderOptions)` loads a `.scene` file and its asset project (through `AssetProjectLoader`), renders, and writes a PNG through `PngFile` (StbImageWriteSharp 1.16.7).

## Extraction rules

- Entities are read in id order, which is document order for a world built from a document. Names come from `NameComponent`, or `Entity <id>` for unnamed runtime entities.
- World matrix = scale, then rotation (`Rotation.FromEulerDegrees`), then translation, then the `HierarchyComponent` parent chain. Parent cycles and missing parents throw `InvalidOperationException`. Zero-scale objects are skipped with a warning.
- Camera: the override, else the first object with `CameraComponent`, else a default at (0, 4, -8) looking at the origin. A camera with `Projection = Orthographic` uses `RenderCamera.Orthographic` with a view height of `2 * OrthographicSize`, which is what 2D scenes use.
- Meshes: a valid mesh asset id loads `MeshData`; empty, invalid or missing ids draw the built-in cube with a warning. Materials give base colour and texture; no material means #B8BEC6 grey.
- Sprites: texture pixels / 100 = world size. A missing sprite draws a 1x1 magenta placeholder with a warning.
- Lights: the first directional light, travelling along its world forward; extras warn. Point lights use world position and radius sqrt(intensity / 0.01), so falloff ends where intensity / distance² drops to 0.01. Ambient is a fixed 0.25 grey.

## GPU side

- GLSL 450 sources in `Shaders/` are embedded resources, compiled at runtime with Veldrid.SPIRV 1.0.15 (`CreateFromSpirv`, cross-compiled to MSL on Metal). Pipelines: `lit` (base colour × texture, Lambert sun + ambient + point lights, back-face culling), `sprite` (alpha blend, no depth write, no culling) `grid` (lines on y = 0) and `overlay` (alpha blend, no depth test or write, no culling, pixel-space orthographic projection from `CreateOrthographicOffCenter`). Overlay elements pack into one non-indexed vertex stream (`OverlayPacker`); each element is one draw with its own dynamic-offset slot, rects bind the shared white texel and text binds the size's atlas. The overlay shader flips v like the sprite one, so `FontAtlas` mirrors v to cancel it back out.
- Every stage reads one uniform block, `DrawUniforms` (frame and object data together). Veldrid.SPIRV numbers Metal buffers by first use rather than by set, so two blocks in one stage could bind to the wrong slots.
- All draw uniforms are written into one buffer before recording and bound with dynamic offsets, so no uniform buffer is updated between draws inside a command list.
- GPU meshes and textures are cached by the caller's key and uploaded again when the data instance for a key changes. Using one key with two instances in the same frame throws.
- Draw order: opaque items, grid, then sprites by sorting order and back to front. Pixels are read back through a staging texture, and a 1x1 flush framebuffer makes clears apply even when nothing draws.

## Consumers

- `tools/LuauEngine.RenderScene`: `--scene <path> --out <png> [--width --height --project --grid --editor-camera]`. `--editor-camera` passes the default `EditorCamera` view as the override camera.
- `tools/LuauEngine.RunScene` and MCP `run_scene` render the last frame of a running world including its HUD overlay; see [[Game Loop and Input]].
- MCP `render_scene` in [[Engine MCP Server]].
- The [[Editor Shell]] viewport through `ViewportRenderSession`, with the editor camera as the override camera unless Scene Camera is on.
- The "Scene rendering" check in [[Architecture Validation]].


Sprite atlas regions are carried on `RenderSprite.SourceRect` and packed into the tail of `DrawUniforms` as `TextureRect`. Tilemaps and sprite animation extraction both use that path, so normal sprites still use the default full-texture `(0, 0, 1, 1)` rect.

## Links

- Reads [[Scene Document Model]] documents and [[Asset Pipeline]] data.
- Replaces the probe renderer from the [[Runtime Rendering Spike]].
