---
title: Runtime Rendering Spike
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Runtime Rendering Spike

`LuauEngine.Runtime` owns the first shared simulation primitives. `FixedTimestepLoop` accumulates variable frame times and runs fixed simulation steps. `ProbeSimulation` remains the simple managed probe used by tests.

`LuauEngine.Rendering` owns the narrow renderer boundary. `IOffscreenRenderer` exposes width, height, backend name, and `Render`, which returns CPU RGBA pixels through `RenderedFrame`. `VeldridOffscreenRenderer` is the provisional implementation and keeps Veldrid types inside the rendering assembly.

The editor viewport creates a small offscreen renderer, advances a prepared Luau probe script through the fixed timestep on a dispatcher timer, converts RGBA pixels to Avalonia BGRA bitmap frames, and places the bitmap behind the existing editor overlays. The offscreen path is intentionally CPU-copied; native surface embedding is deferred until profiling shows a need.

## Links

- Uses the fixed timestep and renderer checks in [[Architecture Validation]].
- Supplies the live frame layer inside the [[Editor Shell]] viewport.
- Receives probe intensity from [[Luau Scripting]].
