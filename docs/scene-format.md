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

Version `1` supports 20 serialized component types:

- `transform`: position, `rotationDegrees`, and scale.
- `camera`: `fieldOfViewDegrees`, `nearClip`, `farClip`, `projection` (`perspective` or `orthographic`), and `orthographicSize` (half the view height in world units).
- `postProcessing`: `bloomThreshold`, `bloomIntensity`, `vignetteStrength`, `brightness`, `contrast`, `saturation`, and optional `postEffectAssetId`.
- `light`: `kind` (`directional` or `point`), `color` (`#RRGGBB`), and `intensity`.
- `meshRenderer`: `meshAssetId` and `materialAssetId`.
- `spriteRenderer`: `spriteAssetId` and `sortingOrder`.
- `script`: `scriptAssetId` and `runOn` (`authority` or `everyone`).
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
- `camera`, `audioSource`, `networkReplication`, `screenGui`, and `guiElement` validate numeric bounds and `#RRGGBB` hex colors.
