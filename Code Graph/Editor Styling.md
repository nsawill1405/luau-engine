---
title: Editor Styling
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Editor Styling

`App.axaml` defines the editor's cool grey color resources and shared control styles. The visual direction is a dense Blender-inspired workbench with three surface levels, compact controls, Luau blue selection state, and a floating viewport toolbar. Blue means selected or active. Object and component identity uses the wider kind palette in `KindPalette`. Keep visual changes centralized there before adding one-off colors to individual views.

## Links

- Styles the [[Editor Shell]] through shared brushes and control classes.
