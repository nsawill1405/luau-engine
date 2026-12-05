using System.Numerics;

namespace LuauEngine.Rendering;

internal readonly record struct WorldPose(Matrix4x4 World, Quaternion Rotation)
{
    public static readonly WorldPose Identity = new(Matrix4x4.Identity, Quaternion.Identity);

    public Vector3 Position => World.Translation;
}
