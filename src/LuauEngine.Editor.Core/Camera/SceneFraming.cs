using LuauEngine.Scene;
using Matrix4x4 = System.Numerics.Matrix4x4;
using NumericsVector3 = System.Numerics.Vector3;
using Quaternion = System.Numerics.Quaternion;

namespace LuauEngine.Editor.Core.Camera;

// works out which sphere the editor camera should frame for one object or the whole scene
public static class SceneFraming
{
    // nothing smaller than this is framed, so empties and tiny objects still get a usable view
    public const double DefaultRadius = 1.0;

    // the built-in meshes fill a unit cube, whose corners sit this far from its centre
    private static readonly double UnitCubeBoundingRadius = Math.Sqrt(3.0) * 0.5;

    public static FramingSphere ForObject(SceneDocument document, SceneObject sceneObject)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(sceneObject);

        Matrix4x4 world = WorldMatrix(document, sceneObject);
        NumericsVector3 center = world.Translation;
        double radius = RadiusOf(world);
        return new FramingSphere(center, radius);
    }

    public static FramingSphere ForScene(SceneDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        bool hasBounds = false;
        NumericsVector3 minimum = NumericsVector3.Zero;
        NumericsVector3 maximum = NumericsVector3.Zero;
        foreach (SceneObject sceneObject in document.Objects)
        {
            FramingSphere sphere = ForObject(document, sceneObject);
            NumericsVector3 extent = new((float)sphere.Radius);
            NumericsVector3 sphereMinimum = sphere.Center - extent;
            NumericsVector3 sphereMaximum = sphere.Center + extent;
            if (!hasBounds)
            {
                minimum = sphereMinimum;
                maximum = sphereMaximum;
                hasBounds = true;
                continue;
            }

            minimum = NumericsVector3.Min(minimum, sphereMinimum);
            maximum = NumericsVector3.Max(maximum, sphereMaximum);
        }

        if (!hasBounds)
        {
            return new FramingSphere(NumericsVector3.Zero, DefaultRadius);
        }

        NumericsVector3 center = (minimum + maximum) * 0.5f;
        NumericsVector3 halfSize = (maximum - minimum) * 0.5f;
        double radius = Math.Max(halfSize.Length(), DefaultRadius);
        return new FramingSphere(center, radius);
    }

    private static double RadiusOf(Matrix4x4 world)
    {
        NumericsVector3 axisX = new(world.M11, world.M12, world.M13);
        NumericsVector3 axisY = new(world.M21, world.M22, world.M23);
        NumericsVector3 axisZ = new(world.M31, world.M32, world.M33);
        double largestScale = Math.Max(axisX.Length(), Math.Max(axisY.Length(), axisZ.Length()));
        double meshRadius = largestScale * UnitCubeBoundingRadius;
        return Math.Max(meshRadius, DefaultRadius);
    }

    // scale, then rotation, then translation, then the parent's world, the same order the renderer uses
    private static Matrix4x4 WorldMatrix(SceneDocument document, SceneObject sceneObject)
    {
        Matrix4x4 world = LocalMatrix(sceneObject);
        HashSet<SceneObjectId> visited = new() { sceneObject.Id };
        SceneObjectId? parentId = sceneObject.ParentId;
        while (parentId is SceneObjectId id)
        {
            if (!visited.Add(id))
            {
                throw new InvalidOperationException("Scene object '" + sceneObject.Name + "' is its own ancestor.");
            }

            SceneObject parent = document.FindObject(id)
                ?? throw new InvalidOperationException(
                    "Scene object '" + sceneObject.Name + "' has a parent that is not in the scene.");
            world *= LocalMatrix(parent);
            parentId = parent.ParentId;
        }

        return world;
    }

    private static Matrix4x4 LocalMatrix(SceneObject sceneObject)
    {
        TransformComponent? transform = sceneObject.GetComponent<TransformComponent>();
        if (transform is null)
        {
            return Matrix4x4.Identity;
        }

        NumericsVector3 scale = ToNumerics(transform.Scale);
        NumericsVector3 position = ToNumerics(transform.Position);
        Quaternion rotation = Rotation.FromEulerDegrees(transform.RotationDegrees);
        Matrix4x4 scaleMatrix = Matrix4x4.CreateScale(scale);
        Matrix4x4 rotationMatrix = Matrix4x4.CreateFromQuaternion(rotation);
        Matrix4x4 translationMatrix = Matrix4x4.CreateTranslation(position);
        return scaleMatrix * rotationMatrix * translationMatrix;
    }

    private static NumericsVector3 ToNumerics(Vector3 value)
    {
        return new NumericsVector3((float)value.X, (float)value.Y, (float)value.Z);
    }
}
