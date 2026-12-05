---
title: Scene ECS Model
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Scene ECS Model

`LuauEngine.Scene` is the engine-owned scene and ECS foundation. `SceneDocument` stores ordered scene objects with stable `SceneObjectId` values, parent references, names, and typed component data. Sibling order is the order in `Objects`. `RemoveObject` removes an object with all its descendants, and `MoveAfter` moves an object to directly after a sibling. `SceneSerializer` writes human-readable JSON and rejects unknown component types, unsupported component versions, unknown fields, duplicate IDs, missing parents, and parent cycles.

`EcsWorld` creates integer runtime `Entity` values and stores typed `EngineComponent` instances by component type. `SceneWorldFactory` instantiates a document into a world, generates `NameComponent` and `HierarchyComponent`, and clones serialized components so runtime mutation does not edit the scene document.

The current model is deliberately small. It supports transform, camera, light, mesh renderer, sprite renderer, script asset reference, network identity, network replication, and runtime-only network spawn components. Systems, prefab instances, editor-only nodes, rigid bodies, colliders, and serialized script fields are still follow-up work.

## Links

- Edited in the editor through the observable adapters in [[Scene Document Model]], which save and load documents with `SceneSerializer`.
- Will provide component state to [[Luau Scripting]].
- Will instantiate entities rendered through [[Runtime Rendering Spike]].
