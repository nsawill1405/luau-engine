using LuauEngine.Scene;
using Matrix4x4 = System.Numerics.Matrix4x4;
using NumericsVector3 = System.Numerics.Vector3;
using Quaternion = System.Numerics.Quaternion;

namespace LuauEngine.Rendering;

// world = local scale, then rotation, then translation, then the parent's world, up the parent chain
internal static class SceneWorldPoses
{
    public static Dictionary<SceneObjectId, WorldPose> Compute(SceneDocument document)
    {
        Dictionary<SceneObjectId, SceneObject> objectsById = new();
        foreach (SceneObject sceneObject in document.Objects)
        {
            objectsById.Add(sceneObject.Id, sceneObject);
        }

        Dictionary<SceneObjectId, WorldPose> poses = new();
        foreach (SceneObject sceneObject in document.Objects)
        {
            HashSet<SceneObjectId> visiting = new();
            Resolve(sceneObject, objectsById, poses, visiting);
        }

        return poses;
    }

    private static WorldPose Resolve(
        SceneObject sceneObject,
        Dictionary<SceneObjectId, SceneObject> objectsById,
        Dictionary<SceneObjectId, WorldPose> poses,
        HashSet<SceneObjectId> visiting)
    {
        if (poses.TryGetValue(sceneObject.Id, out WorldPose cached))
        {
            return cached;
        }

        if (!visiting.Add(sceneObject.Id))
        {
            throw new InvalidOperationException("Scene object '" + sceneObject.Name + "' is its own ancestor.");
        }

        WorldPose parentPose = WorldPose.Identity;
        if (sceneObject.ParentId is SceneObjectId parentId)
        {
            if (!objectsById.TryGetValue(parentId, out SceneObject? parent))
            {
                throw new InvalidOperationException(
                    "Scene object '" + sceneObject.Name + "' has a parent that is not in the scene.");
            }

            parentPose = Resolve(parent, objectsById, poses, visiting);
        }

        WorldPose localPose = LocalPose(sceneObject.GetComponent<TransformComponent>());
        Matrix4x4 world = localPose.World * parentPose.World;
        Quaternion rotation = Quaternion.Concatenate(localPose.Rotation, parentPose.Rotation);
        WorldPose pose = new(world, rotation);
        poses.Add(sceneObject.Id, pose);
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

    public static NumericsVector3 ToNumerics(LuauEngine.Scene.Vector3 value)
    {
        return new NumericsVector3((float)value.X, (float)value.Y, (float)value.Z);
    }
}
