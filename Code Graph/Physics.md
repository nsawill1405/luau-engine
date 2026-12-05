---
title: Physics
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Physics

`LuauEngine.Physics` runs 3D physics on BepuPhysics 2.4.0. Bepu types stay inside the project. The public surface is `PhysicsWorld`, `PhysicsSettings`, and `RaycastHit`, and they use engine `Entity` and `Vector3` values. 2D physics is not started.

`PhysicsWorld` owns one Bepu `Simulation` and its `BufferPool`, and `Dispose` releases both. It steps without a thread dispatcher, so the same inputs give the same results on every run.

## Sync

`Sync(EcsWorld)` gives each entity with a `TransformComponent` and a collider one Bepu collidable. An entity with no rigidbody, or a `Static` rigidbody, becomes a Bepu static. `Kinematic` and `Dynamic` rigidbodies become bodies. Sync removes collidables for entities that were destroyed or no longer have a collider. It throws if an entity has two colliders, or a rigidbody without a collider.

Collider sizes are multiplied by the transform scale when the collidable is created. A box scales per axis. A sphere uses the largest axis. A capsule uses the larger of X and Z for its radius and Y for its length. The collider `Center` is scaled the same way and rotated with the transform. Sync builds a `BodyDefinition` from the shape, scaled sizes, center, body kind, mass, layer, and trigger flag, then recreates the collidable when the definition changes. A recreated body loses its velocity. `UseGravity` and damping changes update in place.

## Step

`Step(world, deltaSeconds)` runs Sync, pushes transforms in, simulates, and pulls dynamic poses back out.

- Static colliders whose transform changed are moved with `Statics.ApplyDescription`.
- Kinematic bodies get the velocity that reaches the new transform in one step, so contacts push dynamic bodies. After the step the pose is set exactly to the target.
- Dynamic bodies are owned by physics. Each step writes `Position` and `RotationDegrees` (through `Rotation`) back to the transform. If game code changed the transform since the last step, the body is moved there instead, which works as a teleport.

Gravity and damping are applied per body in the pose integrator callbacks. The callbacks map each active body index to its handle and look up `BodyMotion` (use gravity, linear damping, angular damping) in `BodyRegistry`. Damping is the fraction of velocity lost per second. Kinematic bodies skip velocity integration.

`GetLinearVelocity` works on dynamic and kinematic bodies. `SetLinearVelocity` and `ApplyImpulse` only take dynamic bodies, and they wake the body. All three throw for statics and for entities that have no body yet.

## Layers, triggers, and raycasts

Two colliders interact only when each one's `CollidesWith` mask has the other's `Layer` bit. `AllowContactGeneration` in the narrow phase checks this. It also skips pairs with no dynamic body unless one side is a trigger.

A trigger pair records its overlap but returns false from `ConfigureContactManifold`, so Bepu creates no contact constraint and the other body is not slowed.

`Raycast` returns the closest hit within `maxDistance` whose layer is in the mask. It ignores triggers. The direction is normalized, so `Distance` is in world units.

## Contact events

During the narrow phase, `NarrowPhaseCallbacks` records every pair with a contact at least -0.001 deep in a lock-protected `ContactCollector`. The pair is stored with the lower entity id first. After the step, `ContactEventTracker` compares that set with the previous step's set. It raises `ContactEnded` and `TriggerExited`, then `ContactBegan` and `TriggerEntered`, sorted by entity id, on the thread that called `Step`.

Bepu does not run the narrow phase for sleeping bodies. A touching pair whose bodies are all asleep or static is carried over, so a body that falls asleep on the ground does not end its contact. Removed bodies are not resting, so their pairs end on the next step.

## Authority

Physics runs wherever game code calls `Step`, which is the host in a co-op session. It only writes `TransformComponent`. Replication then publishes those transforms like any other change. Physics has no link to networking.

## Links

- Reads transforms and physics components from the [[Scene ECS Model]].
- Has its stack check in [[Architecture Validation]].
- Feeds host-side transforms to [[Co-op Networking]].
