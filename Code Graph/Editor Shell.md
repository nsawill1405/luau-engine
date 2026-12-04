---
title: Editor Shell
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Editor Shell

The Avalonia editor owns the Studio-style layout: menu bar, toolbar, hierarchy, viewport, bottom dock, inspector, and status bar. `MainWindowViewModel` is the coordination point for selection, scene actions, play state, console entries, assets, and modal editor confirmations. The viewport is still a styled placeholder, not a renderer surface.

## Links

- Edits nodes from the [[Scene Document Model]] through selection, hierarchy actions, and inspector bindings.
- Uses [[Editor Styling]] for shared panel, button, text, and viewport visuals.
