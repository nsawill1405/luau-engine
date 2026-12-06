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

- `SceneNode` wraps one `SceneObject`. Its `Name` setter writes to the object and rejects blank names. `Kind` is derived from the components: camera, light, mesh renderer, sprite renderer, ScreenGui, UI element, or empty; tilemaps and sprite animators still display as empty scene-node kinds with component cards. Owner peer state and `IsFilterVisible` stay on the node and are never saved.
- One synthetic root node, "Main Scene", has no scene object. Its children are the document's top-level objects, and it is never saved or editable.
- `TransformState` exposes nine per-axis doubles for two-way XAML binding and writes new `Vector3` values back to the object's `TransformComponent`. Every node needs a transform. Open adds a default one to objects that lack it and marks the scene dirty.
- `SceneComponent` is a display item (name, category, component) for each real component. `SceneNode.RemoveComponent` removes one from the object and the node.
- `ComponentFieldCatalog.For(component)` returns a hand-written list of `ComponentField` descriptors for every component `SceneComponent.Describe` supports, one per public settable property. Each field has a `ComponentFieldKind` (Number, Integer, Boolean, Text, Enum, Vector2, Vector3, Color, AssetReference, Layer, LayerMask), a label, getter and setter lambdas over the concrete component, optional minimum and maximum, enum options, and the asset type for asset references. Collider `Layer` fields (3D and 2D) use the Layer kind, a layer index from 0 to 31 offered as options, because physics treats `Layer` as an index and tests `CollidesWith & (1 << Layer)`. Every `CollidesWith` field uses the LayerMask kind, a `uint` with one bit per layer; `ComponentFieldText.FormatLayerMask` summarises it as "Everything", "Nothing" or the included layer numbers such as "0, 1, 4". The transform and audio listener list no fields. Tilemap cell arrays and sprite animator runtime playback fields are deliberately excluded from generic inspector fields. `ComponentFieldText` formats values and parses inspector text, checking only the field's own range. Cross-field rules, such as far clip beyond near clip, are left to `SceneValidator`, which now also checks camera field of view (0 to 180) and near/far clips.
- `SceneNodeTreeBuilder` builds the node tree from the document. `SceneObjectDuplicator` copies a subtree with new IDs and cloned components, then calls `SceneDocument.MoveAfter` so the copy sits right after its source. `StarterSceneFactory` builds the five-object starter scene.

Sibling order is the order of objects in `SceneDocument.Objects`. `RemoveObject` deletes an object with its descendants.

## Links

- Presented and edited by the [[Editor Shell]] through hierarchical and inspector bindings.
- Saved and loaded through `SceneSerializer` in the [[Scene ECS Model]].
