# Scene format

Scenes are human-readable JSON with format version `1`. They use stable GUID scene object IDs. Runtime entity IDs are separate integer IDs created when a scene is instantiated into an `EcsWorld`.

## Shape

```json
{
  "formatVersion": 1,
  "objects": [
    {
      "id": "5c4f5b47-b91f-4e1d-a378-934a4ad1b7f1",
      "parentId": null,
      "name": "Camera",
      "components": [
        {
          "type": "transform",
          "version": 1,
          "data": {
            "position": { "x": 0, "y": 2, "z": -8 },
            "rotationDegrees": { "x": 10, "y": 0, "z": 0 },
            "scale": { "x": 1, "y": 1, "z": 1 }
          }
        }
      ]
    }
  ]
}
```

Object order is significant. Siblings keep the order in which they appear in the `objects` array. `parentId` references another object in the same scene.

## Component types

Version `1` supports 23 serialized component types:

- `transform`: position, `rotationDegrees`, and scale.
- `camera`: `fieldOfViewDegrees`, `nearClip`, `farClip`, `projection` (`perspective` or `orthographic`), and `orthographicSize` (half the view height in world units).
- `postProcessing`: `bloomThreshold`, `bloomIntensity`, `vignetteStrength`, `brightness`, `contrast`, `saturation`, and optional `postEffectAssetId`.
- `light`: `kind` (`directional`, `point` or `spot`), `color` (`#RRGGBB`), and `intensity`. Spot lights also carry `innerConeAngleDegrees` and `outerConeAngleDegrees` (both in `0..90`, inner `<=` outer, defaults `20` and `35`); the keys are only written for spot lights or non-default values, and older scenes load with the defaults.
- `meshRenderer`: `meshAssetId` and `materialAssetId`.
- `spriteRenderer`: `spriteAssetId` and `sortingOrder`.
- `tilemap`: `tilesetAssetId`, `width`, `height`, `cellSize`, `sortingOrder`, `collisionEnabled`, `collisionLayer`, `collisionMask`, and row-major integer `tiles`; `0` is empty. Width, height, tile count, cell size, tile ids, and collision layer are validated.
- `spriteAnimator`: `animationAssetId`, `initialClip`, `autoPlay`, non-negative finite `speed`, and `sortingOrder`. Runtime playback state is not serialized, and the component cannot share an object with `spriteRenderer`.
- `script`: `scriptAssetId` and `runOn` (`authority` or `everyone`). Optional `properties` holds per-object overrides for `-- @field` declarations as `"name": { "type": "number" | "boolean" | "string" | "vector3", "value": ... }` entries (vectors serialize as `[x, y, z]`); the key is omitted when empty.
- `particleEmitter`: `enabled`, `emissionRate` (per second, `>= 0`), `lifetime` (seconds, `> 0`), `speed`, `spreadDegrees` (`0..180`), `startSize`, `endSize`, `startColor` / `endColor` (`#RRGGBB`), `gravity` and `maxParticles` (`1..512`). Particles render as soft billboards evaluated deterministically from the frame clock.
- `networkReplication`: `replicateTransform`, `assignToJoiningPeer`, `authority` (`host` or `owner`), and `maxOwnerSpeed`.
- `networkPlayer`: marks one scene object as the per-peer player spawn template (requires `networkReplication`).
- `rigidbody`: 3D `bodyType` (`static`, `dynamic`, `kinematic`), `mass`, `useGravity`, `linearDamping`, `angularDamping`, `freezeRotation`.
- `boxCollider`: `size`, `center`, `isTrigger`, `layer` (0..31), `collidesWith` bitmask.
- `sphereCollider`: `radius`, `center`, `isTrigger`, `layer`, `collidesWith`.
- `capsuleCollider`: `radius`, `length`, `center`, `isTrigger`, `layer`, `collidesWith`.
- `rigidbody2d`: 2D `bodyType`, `mass`, `gravityScale`, `linearDamping`.
- `boxCollider2d`: 2D `size`, `offset`, `isTrigger`, `layer`, `collidesWith`, `friction`, `bounciness`.
- `circleCollider2d`: 2D `radius`, `offset`, `isTrigger`, `layer`, `collidesWith`, `friction`, `bounciness`.
- `audioSource`: `clipAssetId`, `volume`, `pitch`, `loop`, `playOnStart`, `spatial`, `minDistance`, `maxDistance`, `priority`.
- `audioListener`: receives 3D spatial audio (at most one per scene).
- `screenGui`: `enabled`, `displayOrder`, `referenceWidth`, `referenceHeight`.
- `guiElement`: `kind` (`frame`, `textLabel`, `textButton`, `progressBar`), `anchor`, `position`, `size`, `visible`, `zIndex`, `backgroundColor`, `backgroundOpacity`, `borderColor`, `borderThickness`, `text`, `textColor`, `fontSize`, `progress`, `fillColor`.

Every component carries its own `version`. Unknown component types, unsupported versions, and unknown fields fail deserialization instead of being ignored. Missing known fields take their defaults.

`NameComponent`, `HierarchyComponent`, `ColorTintComponent`, `NetworkIdentityComponent`, `NetworkSpawnComponent`, and `SceneObjectReferenceComponent` are runtime-generated ECS components and cannot appear in `.scene` files.

## Validation rules

- Object IDs must be unique and non-empty.
- Parent IDs must reference objects in the same scene, with no self-parenting or cycles.
- Object names cannot be empty.
- An object cannot contain two components of the same CLR type.
- 3D and 2D physics components cannot be mixed on the same object; `rigidbody` requires a 3D collider and `rigidbody2d` requires a 2D collider; at most one collider per object.
- At most one `audioListener` and one `networkPlayer` can exist per scene; `networkPlayer` requires `networkReplication`.
- `camera`, `audioSource`, `networkReplication`, `screenGui`, `guiElement`, `tilemap`, and `spriteAnimator` validate numeric bounds, references, and `#RRGGBB` hex colors where applicable.

## Assets referenced from scenes

- **Meshes**: `meshAssetId` accepts a project mesh asset GUID or a built-in primitive id: `builtin:cube`, `builtin:sphere`, `builtin:cylinder`, `builtin:capsule`, `builtin:plane`. Mesh assets import from `.obj`, `.gltf` and `.glb` (glTF 2.0 binary containers and JSON with base64 or external `.bin` buffers; primitives merge into one mesh).
- **Prefabs**: `.prefab` files use the same JSON shape as scenes and store one reusable subtree. They instantiate through the editor or `scene.spawn` with fresh object IDs on every instantiation.
- **Scripts**: `scriptAssetId` references a `.luau` asset. Its `-- @field` comment declarations define which `properties` entries the inspector edits.
