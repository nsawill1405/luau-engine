---
title: Scene Document Model
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Scene Document Model

`SceneNode`, `TransformState`, `SceneComponent`, and `SceneNodeKind` form the editor's temporary scene document. Nodes are observable so the inspector can edit names and transforms directly, while duplication manually clones transform state, components, and children. This is editor state only; it is not the runtime ECS or serialized scene format. [[Scene ECS Model]] now owns that engine representation, and the editor document should migrate onto it rather than growing a parallel model.

## Links

- Presented and edited by the [[Editor Shell]] through hierarchical and inspector bindings.
