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

`LuauEngine.Scene` is the engine-owned scene and ECS foundation. `SceneDocument` stores ordered scene objects with stable `SceneObjectId` values, parent references, names, and typed component data. Sibling order is the order in `Objects`. `RemoveObject` removes an object with all its descendants, and `MoveAfter` and `MoveBefore` move an object to directly after or before a sibling. Entities created by `SceneWorldFactory` get ids in document order, so runtime systems that walk entities in id order see siblings in the same order as the outliner and the saved file. `SceneSerializer` writes human-readable JSON and rejects unknown component types, unsupported component versions, unknown fields, duplicate IDs, missing parents, and parent cycles.

`EcsWorld` creates integer runtime `Entity` values and stores typed `EngineComponent` instances by component type. `SceneWorldFactory` instantiates a document into a world, generates `NameComponent` and `HierarchyComponent`, and clones serialized components so runtime mutation does not edit the scene document.

The current model is deliberately small. It supports transform, camera, light, mesh renderer, sprite renderer, script asset reference, audio source, audio listener, network identity, network replication, and runtime-only network spawn components. Systems, prefab instances, editor-only nodes, and serialized script fields are still follow-up work.

Physics components are serialized as `rigidbody`, `boxCollider`, `sphereCollider`, and `capsuleCollider`. The three colliders share the abstract `ColliderComponent` base, which holds `Center`, `IsTrigger`, `Layer`, and `CollidesWith`. `SceneValidator` hands physics rules to `PhysicsComponentValidator`: an object has at most one collider, a rigidbody needs a collider, dynamic mass is positive and finite, collider sizes are positive and finite, layers are 0 to 31, and damping is between 0 and 1. The rigidbody's `freezeRotation` field is optional: System.Text.Json leaves the property at its default (false) when the field is missing, while unknown fields still fail through `UnmappedMemberHandling.Disallow`. The serializer always writes it.

2D physics components are serialized as `rigidbody2d` (body type, mass, gravity scale, linear damping), `boxCollider2d`, and `circleCollider2d`. The colliders share `Collider2DComponent`, which holds `Offset` (a scene `Vector2`, serialized as `{ "x", "y" }` like `Vector3`), `IsTrigger`, `Layer`, `CollidesWith`, `Friction` (default 0.4), and `Bounciness` (default 0). `Physics2DComponentValidator` allows one 2D collider per object, requires a 2D collider for a 2D rigidbody, rejects objects that mix 2D and 3D physics, and checks positive finite sizes and mass, a finite gravity scale, layers 0 to 31, and friction, bounciness, and damping between 0 and 1.

`CameraComponent` has `Projection` (`Perspective` by default, or `Orthographic`) and `OrthographicSize` (half the view height, default 5). `CameraComponentValidator` checks that the projection is defined and the size is positive and finite. Missing fields take their defaults on load, so older scenes stay perspective.

Audio components are serialized as `audioSource` and `audioListener`. `AudioComponentValidator` checks volume, pitch, distance range, and priority range, and allows at most one audio listener in a scene.

`Rotation` converts `TransformComponent.RotationDegrees` to and from `System.Numerics.Quaternion`. Angles apply Z (roll), then X (pitch), then Y (yaw), the same as `Quaternion.CreateFromYawPitchRoll(Y, X, Z)`. At pitch ±90 degrees, `ToEulerDegrees` puts all of the shared yaw and roll into yaw and returns zero roll.

## Links

- Edited in the editor through the observable adapters in [[Scene Document Model]], which save and load documents with `SceneSerializer`.
- Will provide component state to [[Luau Scripting]].
- Will instantiate entities rendered through [[Runtime Rendering Spike]].
- Supplies transforms and 2D and 3D colliders to [[Physics]].
- Supplies transforms and audio components to [[Audio]].
