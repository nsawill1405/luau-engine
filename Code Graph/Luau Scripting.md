---
title: Luau Scripting
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Luau Scripting

`LuauEngine.Scripting` owns the managed boundary around the pinned Luau 0.749 native bridge. `LuauRuntime` owns one VM. Host functions are registered in namespaces, `Seal()` freezes the base libraries and globals with `luaL_sandbox`, and only then can modules load. `LoadModule` compiles a chunk with its asset-style path as the chunk name, runs it in a new sandboxed thread, and requires a returned table. `CreateInstance` makes a per-entity table whose metatable indexes that module, so `self` holds instance state while methods stay shared.

The native C ABI is deliberately narrow. It creates and destroys VMs, registers host functions, seals the VM, reads call arguments, pushes return values, loads modules, creates and seeds instances, calls methods, releases references, and sets the call budget. Managed code never sees `lua_State` except as an opaque call handle.

Host calls cross the boundary once. A native trampoline reads the arguments, invokes the rooted C# callback, and only raises a Lua error after that callback has returned. C# type errors and unexpected host exceptions become Lua errors through the same path. Managed exceptions never propagate into native code.

Scripts cannot use file or process APIs. Luau does not expose `io`, `require`, `loadstring`, or `os.execute` here. Each module thread receives a sandboxed global table, so global writes in one module do not leak into another. `print` is a host function and raises the runtime's `Printed` event instead of writing to stdout.

Every module or method call runs under the configured time budget, measured as CPU time on the calling thread, so a busy machine that pauses the thread does not count against the script. The VM interrupt aborts runaway scripts with `script exceeded its time budget (N ms)`, and the VM remains usable. Method errors include the asset path, line, and a `stack:` traceback.

The scripting project builds `libluau_bridge.dylib` with CMake when the native output is missing or stale. The library is copied as project output and travels through project references, so tests and stack validation can load it from their own output directories. The resolver also accepts `LUAU_BRIDGE_PATH` and the repository's `artifacts/luau-bridge-build` copy as fallbacks.

The gameplay namespaces (transform, input, physics, audio and the rest) and the ECS script lifecycle live in [[Script System]], built on `LuauRuntime.Register`, instance field seeding, and lifecycle method calls. The ABI also grows one array helper there: `luau_bridge_call_push_number_array` pushes a Lua list table for overlap queries.

## Links

- Builds on the pinned native bridge validated in [[Architecture Validation]].
- Will attach scripts to entities in the [[Scene ECS Model]].
- Loads scripts produced by the [[Asset Pipeline]].

## Instance field reads

`luau_bridge_instance_get_field` reads one field off an instance table with its type tag (the same ids as call argument types) and payload: number in a double, vector in three floats, strings into a caller buffer with the full length reported. The managed wrapper `LuauRuntime.GetInstanceField` returns a `LuauInstanceField` record; synced script state replication is built on it.
