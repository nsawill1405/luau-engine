---
title: Architecture Validation
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Architecture Validation

`tools/LuauEngine.StackValidation` is the executable smoke test for the engine dependency stack. It validates fixed timestep behavior, scene rendering (a lit red cube checked by pixel, plus the starter scene written to `artifacts/render/starter.png`, uploaded as a CI artifact), the pinned native Luau bridge, LiteNetLib loopback networking, and a BepuPhysics sphere settling on a static box. `tools/validate-stack.sh` builds the native bridge before running the validator. `docs/validation/architecture-stack.md` records the decisions, evidence, platform risks, and remaining gaps.

## Links

- Validates the renderer and editor assumptions behind the [[Editor Shell]].
- Informs the runtime and scripting boundaries planned in the [[Scene Document Model]].
- Provides the validated bridge behind [[Luau Scripting]].
- Checks the Bepu setup behind [[Physics]].
- Renders through [[Rendering]] on Metal (macOS) and lavapipe Vulkan (Linux).
