---
title: Asset Pipeline
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Asset Pipeline

`LuauEngine.Assets` owns stable asset identity and importing. Every supported file under a project's `assets/` folder has a sidecar meta file with format version, GUID id, and importer type. `AssetDatabase.Refresh` creates missing metas, keeps ids stable when source and meta move together, reports orphaned metas without deleting them, and excludes both sides of a duplicate-id conflict. Bad meta files go into the refresh result instead of being swallowed or crashing the scan.

`AssetId` formats as a lowercase GUID in `D` form. Asset paths in `AssetRecord` are project-relative and use `/` separators. `AssetDatabase.Load<T>` imports the runtime representation for the asset type and caches it by id plus source write time, so editing a file causes the next load to import it again. The first importers are UTF-8 scripts, scenes through `SceneSerializer`, PNG textures through StbImageSharp, Wavefront OBJ meshes, RIFF WAV audio, and strict JSON materials. OBJ and WAV parsing stay in the engine because the accepted formats are deliberately narrow and errors need useful line or chunk messages.

OBJ files are right-handed and the world is left-handed, so like Unity the OBJ importer negates X on positions and normals and swaps the last two corners of each triangle. Models from Blender aren't mirrored, and screen winding stays the same, so the renderer's clockwise front face still applies.

`AssetProjectLoader` resolves a scene's project root (given, or the nearest parent with `assets/`) and opens a refreshed `AssetDatabase`, turning refresh errors into warnings. The render and run tools share it.

The editor does not scan the whole filesystem. Opening or saving a scene asks `AssetDatabase.FindProjectRoot` for the nearest parent containing `assets/`, then the Assets panel shows that database. Scenes outside a project show the empty-state message instead of pretending there is a project. The MCP server treats its workspace root as the project root and exposes `list_assets` and `refresh_assets`.


`.tileset` and `.spriteanim` are strict JSON assets. Tilesets describe atlas cell dimensions for tilemaps. Sprite animations add named clips with explicit frame orders, per-clip frame rates, and loop flags; the Inspector asset editor writes them through `SpriteAnimationSerializer` only after validation passes.

## Links

- Fills the Assets panel in the [[Editor Shell]].
- Loads scenes from the [[Scene Document Model]].
- Exposes project assets through the [[Engine MCP Server]].
