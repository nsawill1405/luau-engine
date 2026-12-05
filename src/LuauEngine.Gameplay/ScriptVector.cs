using LuauEngine.Scene;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Gameplay;

// Luau vectors are float triples; scene transforms are double triples
internal static class ScriptVector
{
    public static NumericsVector3 ToNumerics(Vector3 value)
    {
        return new NumericsVector3((float)value.X, (float)value.Y, (float)value.Z);
    }

    public static Vector3 ToScene(NumericsVector3 value)
    {
        return new Vector3(value.X, value.Y, value.Z);
    }
}
