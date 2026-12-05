---
title: Editor Shell
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Editor Shell

The Avalonia editor owns the workbench-style layout: menu/workspace top bar, dominant viewport, right-side outliner and properties stack, bottom output/assets dock, and status bar. `MainWindowViewModel` is the coordination point for selection, scene actions, play state, console entries, assets, network status, and modal editor confirmations. The viewport shows the open scene drawn by [[Rendering]] from the scene's first camera, under the floating tool pill, axis gizmo, edit-mode label, and a frame-time readout. It redraws only when `SceneVersion` changes (every edit, undo, redo, new, open, save, and asset refresh) or the viewport resizes. Headless sessions skip the GPU renderer, and a missing GPU shows a message instead of a frame. Scene nodes carry optional owner peer state shown in the outliner and inspector, but the editor does not host sessions yet.

The Assets panel is backed by the real asset database rather than a starter list. Saving or opening a scene looks for the nearest parent project containing `assets/`, refreshes that database, and shows records with stable ids and type labels. Outside a project the panel shows a plain empty-state message. `RefreshAssetsCommand` rescans the project and writes a summary plus orphan, conflict, and meta-error details to the console.

The view model holds the open `SceneDocument` and edits it directly: add, delete, duplicate, and add-script commands change the document first and then the matching `SceneNode` subtree. Rename and transform edits reach the document through the node adapters, which raise `Editing` before the write and `Edited` after it. `MainWindowViewModel.Files.cs` handles New, Open, Save, and Save As through `SceneSerializer` and an `ISceneFileDialog`. The Avalonia implementation, `AvaloniaSceneFileDialog`, uses the window's `StorageProvider` with a `*.scene` filter, and tests pass a fake. New and Open show the discard overlay only when the scene is dirty. Open errors go to the console and leave the current scene untouched. The window title and status bar show `SceneFileName` with a trailing dot while there are unsaved changes.

Undo and redo are snapshot based. `SceneHistory` keeps up to 100 `SceneHistoryEntry` values, each holding the serialized scene and selected object id from before an edit. `MainWindowViewModel.History.cs` records an entry before every add, delete, duplicate, add-script, rename, and transform edit. Repeated edits to the same field share a coalesce key, so they undo as one step. Undo and redo deserialize the stored JSON, rebuild the node tree, and restore the selection by object id. `IsDirty` compares the current scene JSON with the last saved JSON, so undoing back to the saved state clears the dot. New and Open clear the history.

`EditorShortcuts` builds key gestures from the platform's command modifier (Cmd on macOS, Ctrl elsewhere). `EditorShortcutRouter` maps a key press to a view model command, and `MainWindow.OnKeyDown` runs it. It commits a focused TextBox's pending text first and skips Delete and Backspace while a TextBox has focus. Closing a dirty window cancels the close and shows the discard overlay with a "Discard and Close" button. Confirming raises `CloseConfirmed`, and the window then closes.

## Links

- Edits nodes from the [[Scene Document Model]] through selection, hierarchy actions, and inspector bindings.
- Uses [[Editor Styling]] for shared panel, button, text, and viewport visuals.
- Draws the viewport through [[Rendering]] with the view model's `ProjectAssets`.
