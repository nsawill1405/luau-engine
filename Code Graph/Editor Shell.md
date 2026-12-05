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

The view model holds the open `SceneDocument` and edits it directly: add, delete, duplicate, and add-script commands change the document first and then the matching `SceneNode` subtree. Rename and transform edits reach the document through the node adapters and raise `Edited`, which sets `IsDirty`. `MainWindowViewModel.Files.cs` handles New, Open, Save, and Save As through `SceneSerializer` and an `ISceneFileDialog`. The Avalonia implementation, `AvaloniaSceneFileDialog`, uses the window's `StorageProvider` with a `*.scene` filter, and tests pass a fake. New and Open show the discard overlay only when the scene is dirty. Open errors go to the console and leave the current scene untouched. The window title and status bar show `SceneFileName` with a trailing dot while there are unsaved changes.

## Links

- Edits nodes from the [[Scene Document Model]] through selection, hierarchy actions, and inspector bindings.
- Uses [[Editor Styling]] for shared panel, button, text, and viewport visuals.
