# Scene format

Status: initial implementation.

Scenes are human-readable JSON with format version `1`. They use stable scene object IDs. Runtime entity IDs are separate integer IDs created when a scene is instantiated into an `EcsWorld`.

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

Version `1` currently supports:

- `transform`: position, rotation in degrees, and scale.
- `camera`: field of view, near clip, far clip, `projection` (`perspective` or `orthographic`), and `orthographicSize` (half the view height in world units).
- `light`: directional or point light data.
- `meshRenderer`: mesh and material asset IDs.
- `spriteRenderer`: sprite asset ID and sorting order.
- `script`: script asset ID.
- `networkReplication`: component replication opt-in flags.
- `rigidbody2d`: 2D body type, mass, gravity scale, and linear damping.
- `boxCollider2d` and `circleCollider2d`: 2D size or radius, `offset` as `{ "x", "y" }`, trigger flag, layer, `collidesWith` mask, friction, and bounciness.

Every component carries its own `version`. Unknown component types, unsupported versions, and unknown fields fail deserialization instead of being ignored. A known field that is missing takes its default, which is how scenes written before `projection` and `orthographicSize` existed still load as perspective cameras.

`NameComponent` and `HierarchyComponent` are runtime-generated ECS components. They are not serialized inside scene objects; names and parent references already exist in the scene document.

## Validation rules

- Object IDs must be unique and non-empty.
- Parent IDs must reference objects in the same scene.
- Parent cycles are invalid.
- Object names cannot be empty.
- An object cannot contain two components of the same CLR type.
