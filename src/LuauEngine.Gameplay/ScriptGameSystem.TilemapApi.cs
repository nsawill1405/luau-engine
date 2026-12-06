using LuauEngine.Scene;
using LuauEngine.Scripting;

namespace LuauEngine.Gameplay;

public sealed partial class ScriptGameSystem
{
    private void RegisterTilemapApi()
    {
        runtime.Register("tilemap", "get_tile", call =>
        {
            if (!TryGetTilemap(call, "tilemap.get_tile", out TilemapComponent? tilemap, out int error))
            {
                return error;
            }

            int x = ReadInteger(call, "tilemap.get_tile", 2, out error);
            if (error != 0)
            {
                return error;
            }

            int y = ReadInteger(call, "tilemap.get_tile", 3, out error);
            if (error != 0)
            {
                return error;
            }

            TilemapComponent resolved = tilemap!;
            return call.Return(resolved.GetTile(x, y));
        });

        runtime.Register("tilemap", "set_tile", call =>
        {
            if (!TryGetTilemap(call, "tilemap.set_tile", out TilemapComponent? tilemap, out int error))
            {
                return error;
            }

            int x = ReadInteger(call, "tilemap.set_tile", 2, out error);
            if (error != 0)
            {
                return error;
            }

            int y = ReadInteger(call, "tilemap.set_tile", 3, out error);
            if (error != 0)
            {
                return error;
            }

            int tileId = ReadInteger(call, "tilemap.set_tile", 4, out error);
            if (error != 0)
            {
                return error;
            }

            TilemapComponent resolved = tilemap!;
            if (!resolved.IsInside(x, y))
            {
                return call.Error("tilemap.set_tile: tile coordinate is outside the tilemap.");
            }

            if (tileId < 0)
            {
                return call.Error("tilemap.set_tile: tile id cannot be negative.");
            }

            resolved.SetTile(x, y, tileId);
            return 0;
        });

        runtime.Register("tilemap", "width", call =>
        {
            if (!TryGetTilemap(call, "tilemap.width", out TilemapComponent? tilemap, out int error))
            {
                return error;
            }

            return call.Return(tilemap!.Width);
        });

        runtime.Register("tilemap", "height", call =>
        {
            if (!TryGetTilemap(call, "tilemap.height", out TilemapComponent? tilemap, out int error))
            {
                return error;
            }

            return call.Return(tilemap!.Height);
        });
    }

    private bool TryGetTilemap(
        LuauCall call,
        string functionName,
        out TilemapComponent? tilemap,
        out int error)
    {
        tilemap = null;
        if (!TryGetEntityArgument(call, functionName, 1, out Entity entity, out error))
        {
            return false;
        }

        if (!RequireContext().World.TryGetComponent(entity, out tilemap))
        {
            error = call.Error(functionName + ": entity " + entity.Id + " does not exist or has no tilemap.");
            return false;
        }

        error = 0;
        return true;
    }

    private static int ReadInteger(LuauCall call, string functionName, int index, out int error)
    {
        double value = call.GetNumber(index);
        if (!double.IsFinite(value) || value != Math.Floor(value) || Math.Abs(value) > int.MaxValue)
        {
            error = call.Error(functionName + ": argument " + index + " must be an integer.");
            return 0;
        }

        error = 0;
        return (int)value;
    }
}
