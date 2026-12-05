# Architecture stack validation

Status: initial validation passing on Linux and macOS CI.

## Result

The core stack is viable:

- Avalonia for the editor.
- Veldrid behind an engine-owned renderer abstraction.
- Official Luau behind a small engine-owned C ABI bridge.
- LiteNetLib for the first reliable-UDP networking transport.
- Fixed-timestep simulation for authoritative game logic.

Veldrid is provisional rather than final. It works and supports the required backends, but its public maintenance status is uncertain. Keep renderer call sites narrow so it can be replaced without rewriting gameplay, scenes, editor panels, networking, or scripting.

## Validation evidence

| Area | Evidence | Decision |
| --- | --- | --- |
| Editor shell | The Avalonia editor launches and the merged Workbench UI supports selection, node editing, play state, and tool state | Accepted |
| Renderer | Veldrid created a headless Vulkan device on the NVIDIA Tesla T4 and a Metal device on macOS CI, cleared an offscreen target, copied it to staging memory, and produced the expected red and alpha channels | Provisionally accepted |
| Luau | Official Luau 0.749 compiled into `luau_bridge`; C# executed `return 6 * 7` through P/Invoke and received `42`; invalid source returned a compile error; a prepared script kept Luau state across repeated calls | Accepted |
| Networking | LiteNetLib completed a reliable ordered loopback ping round trip through the engine-owned host/client transport | Accepted |
| Simulation loop | The fixed-timestep validation ran exactly 60 steps across variable frame times and reached the expected position | Accepted |

Run it with:

```bash
./tools/validate-stack.sh
```

The script builds the pinned native Luau bridge, builds the validator, and runs all four smoke checks.

## Rendering integration decision

The first editor viewport should render offscreen through the renderer abstraction, copy the frame to CPU memory, and display it through an Avalonia bitmap. This avoids fragile native child-window embedding and keeps the editor viewport portable. The runtime/rendering spike now proves this path end to end in the editor: a prepared Luau probe script driven by the fixed timestep controls an offscreen Veldrid frame, the frame is copied to CPU memory, and Avalonia displays it behind the viewport overlays.

Use direct native surface embedding only if readback bandwidth or frame latency becomes a real measured problem.

## Findings and constraints

### Veldrid

- Veldrid 4.9.0 works on modern .NET 8, but the transitive `vk` package expects `libdl` on Linux. Modern glibc exposes `libdl.so.2` instead. The validator registers a small assembly resolver before creating the Vulkan device. If Linux becomes a supported development platform, the runtime needs the same compatibility shim in one central startup location.
- Veldrid queues framebuffer clears until a render pass begins. The validator forces the pass by switching to a second framebuffer before reading the target. Real rendering will normally begin a pass by drawing, so this is mainly a validation-harness concern.
- Veldrid's author no longer publishes regular public updates. This is acceptable only because the renderer is isolated. Do not expose Veldrid types through scene, script, editor, or gameplay APIs.
- Metal support passed in macOS CI. Physical Apple hardware, window resize behavior, and frame pacing still need real-device validation.

### Luau

- The engine should keep the narrow C ABI instead of binding the whole Lua C API directly from C#. That gives one place to control compilation options, error strings, memory ownership, sandbox policy, and later engine API registration.
- Luau is pinned by commit for tag `0.749` and downloaded by hash. Do not track floating `master` builds.
- The current bridge validates one-shot execution, compile errors, numeric globals, prepared scripts, and repeated numeric calls. Script modules, sandboxing, engine objects, coroutines, hot reload, and debugger support remain unimplemented.

### LiteNetLib

- The loopback check proves package compatibility and basic reliable ordered delivery through the engine-owned transport, not internet robustness.
- NAT traversal, host migration, large-message fragmentation policy, encryption, timeouts, and replication bandwidth still need design work.

## Not validated yet

- Renderer resize behavior and frame pacing in the Avalonia viewport.
- Metal rendering on physical macOS hardware rather than CI infrastructure.
- Physics and audio libraries.
- glTF mesh import.
- Network behavior outside loopback.
- Performance under a realistic scene.
