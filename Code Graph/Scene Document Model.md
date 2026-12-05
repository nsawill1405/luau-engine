---
title: Scene Document Model
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Scene Document Model

`SceneNode`, `TransformState`, and `SceneComponent` are thin observable adapters over the [[Scene ECS Model]] document. The editor does not keep its own scene state.

- `SceneNode` wraps one `SceneObject`. Its `Name` setter writes to the object and rejects blank names. `Kind` is derived from the components: camera, light, mesh renderer, sprite renderer, or empty. Owner peer state stays on the node and is never saved.
- One synthetic root node, "Main Scene", has no scene object. Its children are the document's top-level objects, and it is never saved or editable.
- `TransformState` exposes nine per-axis doubles for two-way XAML binding and writes new `Vector3` values back to the object's `TransformComponent`. Every node needs a transform. Open adds a default one to objects that lack it and marks the scene dirty.
- `SceneComponent` is a display item (name, category, component) for each real component.
- `SceneNodeTreeBuilder` builds the node tree from the document. `SceneObjectDuplicator` copies a subtree with new IDs and cloned components, then calls `SceneDocument.MoveAfter` so the copy sits right after its source. `StarterSceneFactory` builds the five-object starter scene.

Sibling order is the order of objects in `SceneDocument.Objects`. `RemoveObject` deletes an object with its descendants.

## Links

- Presented and edited by the [[Editor Shell]] through hierarchical and inspector bindings.
- Saved and loaded through `SceneSerializer` in the [[Scene ECS Model]].
