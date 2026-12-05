using LuauEngine.Scene;
using Matrix4x4 = System.Numerics.Matrix4x4;
using NumericsVector3 = System.Numerics.Vector3;
using Quaternion = System.Numerics.Quaternion;

namespace LuauEngine.Rendering;

// world = local scale, then rotation, then translation, then the parent's world, up the HierarchyComponent chain
internal static class EntityWorldPoses
{
    public static Dictionary<Entity, WorldPose> Compute(EcsWorld world, IReadOnlyList<Entity> entities)
    {
        Dictionary<Entity, WorldPose> poses = new();
        foreach (Entity entity in entities)
        {
            HashSet<Entity> visiting = new();
            Resolve(world, entity, poses, visiting);
        }

        return poses;
    }

    private static WorldPose Resolve(
        EcsWorld world,
        Entity entity,
        Dictionary<Entity, WorldPose> poses,
        HashSet<Entity> visiting)
    {
        if (poses.TryGetValue(entity, out WorldPose cached))
        {
            return cached;
        }

        if (!visiting.Add(entity))
        {
            string name = EntityNames.Of(world, entity);
            throw new InvalidOperationException("Scene object '" + name + "' is its own ancestor.");
        }

        WorldPose parentPose = WorldPose.Identity;
        if (world.TryGetComponent(entity, out HierarchyComponent? hierarchy))
        {
            bool parentExists = world.Entities.Contains(hierarchy.Parent);
            if (!parentExists)
            {
                throw new InvalidOperationException(
                    "Scene object '" + EntityNames.Of(world, entity) + "' has a parent that is not in the scene.");
            }

            parentPose = Resolve(world, hierarchy.Parent, poses, visiting);
        }

        world.TryGetComponent(entity, out TransformComponent? transform);
        WorldPose localPose = LocalPose(transform);
        Matrix4x4 worldMatrix = localPose.World * parentPose.World;
        Quaternion rotation = Quaternion.Concatenate(localPose.Rotation, parentPose.Rotation);
        WorldPose pose = new(worldMatrix, rotation);
        poses.Add(entity, pose);
        return pose;
    }

    private static WorldPose LocalPose(TransformComponent? transform)
    {
        if (transform is null)
        {
            return WorldPose.Identity;
        }

        NumericsVector3 scale = ToNumerics(transform.Scale);
        NumericsVector3 position = ToNumerics(transform.Position);
        Quaternion rotation = Rotation.FromEulerDegrees(transform.RotationDegrees);
        Matrix4x4 scaleMatrix = Matrix4x4.CreateScale(scale);
        Matrix4x4 rotationMatrix = Matrix4x4.CreateFromQuaternion(rotation);
        Matrix4x4 translationMatrix = Matrix4x4.CreateTranslation(position);
        Matrix4x4 local = scaleMatrix * rotationMatrix * translationMatrix;
        return new WorldPose(local, rotation);
    }

    private static NumericsVector3 ToNumerics(LuauEngine.Scene.Vector3 value)
    {
        return new NumericsVector3((float)value.X, (float)value.Y, (float)value.Z);
    }
}
