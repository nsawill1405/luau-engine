---
title: Architecture Validation
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Architecture Validation

`tools/LuauEngine.StackValidation` is the executable smoke test for the engine dependency stack. It validates fixed timestep behavior, scene rendering (a lit red cube and a green cube on the right half checked by pixel, plus the starter scene written to `artifacts/render/starter.png`, uploaded as a CI artifact), the pinned native Luau bridge, LiteNetLib loopback networking, a BepuPhysics sphere settling on a static box, and OpenAL Soft null-backend playback. `tools/validate-stack.sh` builds the native bridge before running the validator. `docs/validation/architecture-stack.md` records the decisions, evidence, platform risks, and remaining gaps.

The mandatory AEL spec in `.ael/system.k` is the machine-checked half of architecture validation. It assigns production source to foundation, services, composition, and shell layers, and `ael check` rejects upward source imports such as scene code importing gameplay or editor code. Use `ael --no-daemon map` and `ael --no-daemon contract <file>` for architecture orientation; this graph still carries the behavioral traps and implementation judgement AEL does not model.

## Links

- Validates the renderer and editor assumptions behind the [[Editor Shell]].
- Informs the runtime and scripting boundaries planned in the [[Scene Document Model]].
- Provides the validated bridge behind [[Luau Scripting]].
- Checks the Bepu setup behind [[Physics]].
- Renders through [[Rendering]] on Metal.
- Checks the silent OpenAL setup behind [[Audio]].
