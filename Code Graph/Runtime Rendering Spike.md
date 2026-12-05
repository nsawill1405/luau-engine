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

The clear-colour probe renderer from this spike has been replaced by the scene renderer described in [[Rendering]]. The offscreen, CPU-copied frame path it proved is still how the editor viewport shows frames; native surface embedding is deferred until profiling shows a need.

## Links

- Uses the fixed timestep and renderer checks in [[Architecture Validation]].
- Superseded for rendering by [[Rendering]].
