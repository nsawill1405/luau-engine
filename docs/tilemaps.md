# Tilemaps and grid levels

Tilemaps use two pieces:

- a `.tileset` asset describing a texture atlas
- a `Tilemap` scene component storing the grid cells

Tile id `0` is always empty. Positive ids count atlas cells left-to-right, top-to-bottom starting at `1`.

## Tileset asset

```json
{
  "formatVersion": 1,
  "texture": "d0c2d864-48cd-4c07-b83f-b60b8457a7a4",
  "tileWidth": 16,
  "tileHeight": 16,
  "spacing": 0,
  "margin": 0
}
```

`texture` may be `null` while the asset is being set up. `spacing` is the pixel gap between atlas cells and `margin` is the pixel border before the first cell. Create one with `+ Create` then **Tileset** in the Assets browser and paste a texture asset id into the JSON or Inspector reference.

## Tilemap component

Add **Tilemap** to an object. The component carries:

- `Tileset`: `.tileset` asset GUID
- `Width` and `Height` in cells
- `CellSize` in world units before object scale
- `SortingOrder` for 2D draw ordering
- `Collision`, `Collision layer`, and `Collides with`

Cells are row-major over the object's local XY plane. Cell `(0, 0)` is the bottom-left logical cell, `+X` moves right and `+Y` moves up. The grid is centered on the object transform. Resizing preserves the overlapping lower-left region.

## Painting in the viewport

Select the object containing the `Tilemap`. In Select mode a small tile palette appears at the bottom of the viewport:

1. Use `+` and `−` to choose a tile id.
2. Left-click or drag across the grid to paint.
3. Enable **Erase** to write tile `0`.

Painting treats the object transform as the grid plane and supports rotation and scale. A stroke can edit many cells but records one undo entry when the pointer is released. Painting only intercepts the Select tool, so Move, Rotate, and Scale gizmos still work normally.

## Collision

When collision is enabled, non-zero cells become static 2D box colliders inside the play world. They use the tilemap collision layer and mask and follow the current axis-aligned 2D physics limitation: rotation is ignored for collision even though rendering can rotate. Changing tiles with `tilemap.set_tile` rebuilds the generated colliders on the next fixed step.

## Luau API

```luau
local width = tilemap.width(self.entity)
local height = tilemap.height(self.entity)
local id = tilemap.get_tile(self.entity, 3, 2)
tilemap.set_tile(self.entity, 3, 2, 0)
```

`get_tile` returns `0` outside the grid. `set_tile` errors for coordinates outside the grid or negative ids.
