---
title: Editor Shell
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Editor Shell

The Avalonia editor owns the workbench-style layout: menu/workspace top bar, dominant viewport, right-side outliner and properties stack, bottom output/assets dock, and status bar. `MainWindowViewModel` is the coordination point for selection, scene actions, play state, console entries, assets, network status, and modal editor confirmations. The viewport combines the offscreen render probe with a styled scene placeholder and floating tool pill. Scene nodes carry optional owner peer state shown in the outliner and inspector, but the editor does not host sessions yet.

## Links

- Edits nodes from the [[Scene Document Model]] through selection, hierarchy actions, and inspector bindings.
- Uses [[Editor Styling]] for shared panel, button, text, and viewport visuals.
