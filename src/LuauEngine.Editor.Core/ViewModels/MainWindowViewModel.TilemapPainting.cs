using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Camera;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;
using NumericsMatrix4x4 = System.Numerics.Matrix4x4;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Editor.Core.ViewModels;

// one viewport stroke edits many cells but records one undo entry when the pointer is released
public partial class MainWindowViewModel
{
    private string? tilemapStrokeBeforeJson;

    [ObservableProperty]
    private int tilemapPaintTileId = 1;

    [ObservableProperty]
    private bool tilemapEraseMode;

    public bool IsTilemapSelected => CanEditScene && SelectedNode?.HasComponent<TilemapComponent>() == true;

    [RelayCommand]
    private void IncrementTilemapTile()
    {
        TilemapPaintTileId = Math.Min(TilemapPaintTileId + 1, 9999);
    }

    [RelayCommand]
    private void DecrementTilemapTile()
    {
        TilemapPaintTileId = Math.Max(1, TilemapPaintTileId - 1);
    }

    [RelayCommand]
    private void ToggleTilemapEraseMode()
    {
        TilemapEraseMode = !TilemapEraseMode;
    }

    public bool TryBeginTilemapPaint(double x, double y, double viewportWidth, double viewportHeight)
    {
        tilemapStrokeBeforeJson = null;
        return PaintTilemapAt(x, y, viewportWidth, viewportHeight);
    }

    public bool ContinueTilemapPaint(double x, double y, double viewportWidth, double viewportHeight)
    {
        return PaintTilemapAt(x, y, viewportWidth, viewportHeight);
    }

    public void EndTilemapPaint()
    {
        if (tilemapStrokeBeforeJson is null)
        {
            return;
        }

        history.Record("Paint Tilemap", tilemapStrokeBeforeJson, SelectedObjectId);
        tilemapStrokeBeforeJson = null;
        RefreshDirtyState();
    }

    public bool TryGetTilemapCellAt(
        double x,
        double y,
        double viewportWidth,
        double viewportHeight,
        out int cellX,
        out int cellY)
    {
        cellX = 0;
        cellY = 0;
        if (!TryGetSelectedTilemap(out SceneObject? sceneObject, out TilemapComponent? tilemap))
        {
            return false;
        }

        Ray3 ray = EditorCamera.ScreenPointToRay(x, y, viewportWidth, viewportHeight);
        NumericsMatrix4x4 world = SceneFraming.WorldMatrix(Document, sceneObject!);
        if (!NumericsMatrix4x4.Invert(world, out NumericsMatrix4x4 inverseWorld))
        {
            return false;
        }

        NumericsVector3 localOrigin = NumericsVector3.Transform(ray.Origin, inverseWorld);
        NumericsVector3 localDirection = NumericsVector3.TransformNormal(ray.Direction, inverseWorld);
        if (Math.Abs(localDirection.Z) < 0.000001f)
        {
            return false;
        }

        float distance = -localOrigin.Z / localDirection.Z;
        if (distance < 0f)
        {
            return false;
        }

        NumericsVector3 localHit = localOrigin + (localDirection * distance);
        float cellSize = (float)tilemap!.CellSize;
        float centerX = (tilemap.Width - 1) * 0.5f;
        float centerY = (tilemap.Height - 1) * 0.5f;
        cellX = (int)Math.Floor((localHit.X / cellSize) + centerX + 0.5f);
        cellY = (int)Math.Floor((localHit.Y / cellSize) + centerY + 0.5f);
        return tilemap!.IsInside(cellX, cellY);
    }

    private bool PaintTilemapAt(double x, double y, double viewportWidth, double viewportHeight)
    {
        if (!TryGetSelectedTilemap(out _, out TilemapComponent? maybeTilemap) ||
            !TryGetTilemapCellAt(x, y, viewportWidth, viewportHeight, out int cellX, out int cellY))
        {
            return false;
        }

        TilemapComponent tilemap = maybeTilemap!;
        int tileId = TilemapEraseMode ? 0 : TilemapPaintTileId;
        if (tilemap.GetTile(cellX, cellY) == tileId)
        {
            return true;
        }

        tilemapStrokeBeforeJson ??= SceneSerializer.Serialize(Document);
        tilemap.SetTile(cellX, cellY, tileId);
        AdvanceSceneVersion();
        return true;
    }

    private bool TryGetSelectedTilemap(out SceneObject? sceneObject, out TilemapComponent? tilemap)
    {
        sceneObject = null;
        tilemap = null;
        if (!IsTilemapSelected || SelectedNode?.SceneObject is not SceneObject selected)
        {
            return false;
        }

        tilemap = selected.GetComponent<TilemapComponent>();
        sceneObject = tilemap is null ? null : selected;
        return tilemap is not null;
    }
}
