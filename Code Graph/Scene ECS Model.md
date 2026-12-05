---
title: Scene ECS Model
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Scene ECS Model

Convention: left-handed world, Y up, +Z forward, +X right; `Rotation.FromEulerDegrees` applies Z, then X, then Y.

`LuauEngine.Scene` is the engine-owned scene and ECS foundation. `SceneDocument` stores ordered scene objects with stable `SceneObjectId` values, parent references, names, and typed component data. Sibling order is the order in `Objects`. `RemoveObject` removes an object with all its descendants, and `MoveAfter` moves an object to directly after a sibling. `SceneSerializer` writes human-readable JSON and rejects unknown component types, unsupported component versions, unknown fields, duplicate IDs, missing parents, and parent cycles.

`EcsWorld` creates integer runtime `Entity` values and stores typed `EngineComponent` instances by component type. `SceneWorldFactory` instantiates a document into a world, generates `NameComponent` and `HierarchyComponent`, and clones serialized components so runtime mutation does not edit the scene document.

The current model is deliberately small. It supports transform, camera, light, mesh renderer, sprite renderer, script asset reference, audio source, audio listener, network identity, network replication, and runtime-only network spawn components. Systems, prefab instances, editor-only nodes, and serialized script fields are still follow-up work.

Physics components are serialized as `rigidbody`, `boxCollider`, `sphereCollider`, and `capsuleCollider`. The three colliders share the abstract `ColliderComponent` base, which holds `Center`, `IsTrigger`, `Layer`, and `CollidesWith`. `SceneValidator` hands physics rules to `PhysicsComponentValidator`: an object has at most one collider, a rigidbody needs a collider, dynamic mass is positive and finite, collider sizes are positive and finite, layers are 0 to 31, and damping is between 0 and 1.

Audio components are serialized as `audioSource` and `audioListener`. `AudioComponentValidator` checks volume, pitch, distance range, and priority range, and allows at most one audio listener in a scene.

`Rotation` converts `TransformComponent.RotationDegrees` to and from `System.Numerics.Quaternion`. Angles apply Z (roll), then X (pitch), then Y (yaw), the same as `Quaternion.CreateFromYawPitchRoll(Y, X, Z)`. At pitch ±90 degrees, `ToEulerDegrees` puts all of the shared yaw and roll into yaw and returns zero roll.

## Links

- Edited in the editor through the observable adapters in [[Scene Document Model]], which save and load documents with `SceneSerializer`.
- Will provide component state to [[Luau Scripting]].
- Will instantiate entities rendered through [[Runtime Rendering Spike]].
- Supplies transforms and colliders to [[Physics]].
- Supplies transforms and audio components to [[Audio]].
