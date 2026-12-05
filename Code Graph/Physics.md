---
title: Physics
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Physics

`LuauEngine.Physics` runs 3D physics on BepuPhysics 2.4.0. Bepu types stay inside the project. The public surface is `PhysicsWorld`, `PhysicsSettings`, and `RaycastHit`, and they use engine `Entity` and `Vector3` values. The same project holds a separate 2D engine with no Bepu types in it, described in the 2D physics section below.

`PhysicsWorld` owns one Bepu `Simulation` and its `BufferPool`, and `Dispose` releases both. It steps without a thread dispatcher, so the same inputs give the same results on every run.

## Sync

`Sync(EcsWorld)` gives each entity with a `TransformComponent` and a collider one Bepu collidable. An entity with no rigidbody, or a `Static` rigidbody, becomes a Bepu static. `Kinematic` and `Dynamic` rigidbodies become bodies. Sync removes collidables for entities that were destroyed or no longer have a collider. It throws if an entity has two colliders, or a rigidbody without a collider.

Collider sizes are multiplied by the transform scale when the collidable is created. A box scales per axis. A sphere uses the largest axis. A capsule uses the larger of X and Z for its radius and Y for its length. The collider `Center` is scaled the same way and rotated with the transform. Sync builds a `BodyDefinition` from the shape, scaled sizes, center, body kind, mass, freeze-rotation flag, layer, and trigger flag, then recreates the collidable when the definition changes. A recreated body loses its velocity. `UseGravity` and damping changes update in place.

`RigidbodyComponent.FreezeRotation` (default false, optional in scene files) only affects dynamic bodies. The body is created with a zero `InverseInertiaTensor`, so contacts, friction, and impulses never change its angular velocity and it keeps the rotation it was created or teleported with. Changing the flag recreates the body like other definition changes. Coin Run's player uses it instead of resetting its rotation every step.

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

## 2D physics

`LuauEngine.Physics.TwoD` (folder `src/LuauEngine.Physics/TwoD`) is a small engine of our own for platformer-style scenes. `PhysicsWorld2D` has the same shape as `PhysicsWorld`: `Sync`, `Step`, `Get/SetLinearVelocity` and `ApplyImpulse` (as scene `Vector2`), `Raycast` returning `RaycastHit2D`, plus `OverlapBox` and `OverlapCircle`, which return entities in id order and skip triggers unless `includeTriggers` is set. It raises the same four events with the same pair rules, because it reuses the internal `ContactPair` and `ContactEventTracker`. Nothing sleeps in 2D, so no touching pair is carried over between steps. `PhysicsSettings2D` holds gravity (default (0, -9.81)), velocity iterations (8), and substep count (1). It needs no `Dispose`.

The plane is world XY. Physics writes only X and Y back to the transform and leaves Z alone. Colliders are axis-aligned boxes and circles. Transform rotation is ignored, and bodies have no angular motion. Sizes are scaled by `|scale.x|` and `|scale.y|`, and a circle uses the larger of the two. `Body2DSynchronizer` keeps one `Body2D` per entity with a transform and a 2D collider, stored by entity id in `Body2DStore`. A changed definition updates the body in place, so velocity survives a friction tweak. That differs from 3D, which recreates the body.

Each substep (`Substep2D`) runs these phases in order:

1. Semi-implicit Euler. Velocity gains `gravity * gravityScale * h` and is multiplied by `(1 - damping)^h`, which is the 3D damping rule.
2. `BroadPhase2D` sweep and prune along X, with pairs sorted by entity id. `PairFilter2D` applies the 3D layer rule: both masks must accept the other's layer, and a pair needs a dynamic body or a trigger.
3. `Collision2D` box-box, circle-circle, and circle-box tests, each giving one normal, depth, and point. On an exact tie, box-box picks the vertical axis.
4. `ContactSolver2D` warm starts from `ContactImpulseCache`, then runs sequential impulses with Coulomb friction for the configured iterations. Restitution only applies to approach speeds above 1 m/s, so resting contacts do not jitter.
5. Position integration, then Baumgarte-style correction with slop 0.01 and percent 0.8.

Friction combines as `sqrt(a * b)`, and bounciness as `max(a, b)`. Kinematic bodies get the velocity that reaches their new transform in one step, which pushes and carries dynamic bodies. Their position snaps to the target afterwards. Statics only move when game code moves them. A dynamic body whose transform changed is teleported and keeps its velocity. Every pass runs in entity id order, and impulses live in plain objects with no hash-order dependence, so two worlds given the same input stay identical.

Limits in v1: there is no continuous collision. Keep `maxSpeed * stepSeconds` below half the thinnest collider, or fast bodies can pass through. Rotated boxes are drawn rotated but collide unrotated.

`PhysicsGameSystem2D` in Gameplay wraps `PhysicsWorld2D` the same way `PhysicsGameSystem` wraps `PhysicsWorld`. `ScenePhysicsKinds.Has2D` and `Has3D` let `SceneSimulation` add only the physics systems a world needs.

## Links

- Reads transforms and physics components from the [[Scene ECS Model]].
- Has its stack check in [[Architecture Validation]].
- Feeds host-side transforms to [[Co-op Networking]].

## Kinematic override

`PhysicsWorld.KinematicOverride` and `PhysicsWorld2D.KinematicOverride` are live predicates that force matching dynamic bodies into kinematic mode (statics are never affected). Owner-authoritative replication uses them both ways: on the host the remote-owned entities follow the accepted owner state, and on the owning client every dynamic body except its own follows replication. Because the override is consulted during every `Sync`, ownership changes rebuild bodies as the mode flips.
