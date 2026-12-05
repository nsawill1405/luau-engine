using LuauEngine.Scene;

namespace LuauEngine.Audio;

internal static class OpenAlSpace
{
    public static Vector3 ToOpenAl(Vector3 worldVector)
    {
        return new Vector3(worldVector.X, worldVector.Y, -worldVector.Z);
    }
}
