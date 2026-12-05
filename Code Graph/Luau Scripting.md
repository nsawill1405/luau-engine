---
title: Luau Scripting
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Luau Scripting

`LuauEngine.Scripting` owns the managed boundary around the pinned native Luau bridge. `LuauVirtualMachine` creates and destroys a Luau state, sets numeric globals, executes source once, prepares numeric scripts once, and calls prepared scripts repeatedly without recompiling them. Results use explicit `LuauExecutionResult` and `LuauOperationResult` values rather than exceptions for normal script failures.

The bridge stores prepared chunks in the Luau registry under a `__luau_bridge_script_` prefix. This is enough for the first scripting spike, but it is not a module system. User-facing script loading, sandboxing, engine objects, coroutines, hot reload, and debugger support still need a designed API.

The editor viewport uses a prepared Luau probe script as its simulation state. The fixed timestep writes `dt` into the VM, calls the prepared script, and sends the returned intensity to the offscreen renderer.

## Links

- Builds on the pinned native bridge validated in [[Architecture Validation]].
- Drives the live viewport pulse in [[Runtime Rendering Spike]].
