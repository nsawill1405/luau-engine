using LuauEngine.Editor.Core.Camera;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Editor.Core.ViewModels;

// start-of-drag transform snapshots and anchored move/rotate/scale updates
public partial class MainWindowViewModel
{
    public IReadOnlyList<TransformDragSnapshot> CaptureTransformDragSnapshots()
    {
        List<TransformDragSnapshot> snapshots = new();
        foreach (SceneNode node in AllSelectedNodes())
        {
            TransformState transform = node.Transform;
            NumericsVector3 position = new(
                (float)transform.PositionX,
                (float)transform.PositionY,
                (float)transform.PositionZ);
            System.Numerics.Quaternion rotation = Rotation.FromEulerDegrees(
                new Vector3(transform.RotationX, transform.RotationY, transform.RotationZ));
            NumericsVector3 scale = new(
                (float)transform.ScaleX,
                (float)transform.ScaleY,
                (float)transform.ScaleZ);

            System.Numerics.Matrix4x4 inverseParent = System.Numerics.Matrix4x4.Identity;
            System.Numerics.Quaternion parentRotation = System.Numerics.Quaternion.Identity;
            SceneObject sceneObject = node.RequireSceneObject();
            if (sceneObject.ParentId is SceneObjectId parentId)
            {
                SceneObject? parent = Document.FindObject(parentId);
                if (parent is not null)
                {
                    System.Numerics.Matrix4x4 parentWorld = SceneFraming.WorldMatrix(Document, parent);
                    if (System.Numerics.Matrix4x4.Invert(parentWorld, out System.Numerics.Matrix4x4 inverted))
                    {
                        inverseParent = inverted;
                    }

                    if (System.Numerics.Matrix4x4.Decompose(
                        parentWorld,
                        out _,
                        out System.Numerics.Quaternion decomposedRotation,
                        out _))
                    {
                        parentRotation = System.Numerics.Quaternion.Normalize(decomposedRotation);
                    }
                }
            }

            snapshots.Add(new TransformDragSnapshot(
                node,
                position,
                rotation,
                scale,
                inverseParent,
                parentRotation));
        }

        return snapshots;
    }

    public void ApplyMoveFromSnapshots(
        IReadOnlyList<TransformDragSnapshot> snapshots,
        NumericsVector3 totalWorldDelta,
        NumericsVector3? snapAxis = null)
    {
        if (!CanEditScene || snapshots.Count == 0)
        {
            return;
        }

        NumericsVector3 effectiveDelta = totalWorldDelta;
        if (IsSnapEnabled && snapAxis is NumericsVector3 axis)
        {
            double along = NumericsVector3.Dot(totalWorldDelta, axis);
            double snappedAlong = Snap(along, MoveSnapStep);
            effectiveDelta = axis * (float)snappedAlong;
        }

        isApplyingViewportDrag = true;
        foreach (TransformDragSnapshot snapshot in snapshots)
        {
            NumericsVector3 localDelta = NumericsVector3.TransformNormal(
                effectiveDelta,
                snapshot.InverseParentWorld);
            double newX = snapshot.StartLocalPosition.X + localDelta.X;
            double newY = snapshot.StartLocalPosition.Y + localDelta.Y;
            double newZ = snapshot.StartLocalPosition.Z + localDelta.Z;
            if (IsSnapEnabled && snapAxis is null)
            {
                newX = Snap(newX, MoveSnapStep);
                newY = Snap(newY, MoveSnapStep);
                newZ = Snap(newZ, MoveSnapStep);
            }

            TransformState transform = snapshot.Node.Transform;
            transform.PositionX = newX;
            transform.PositionY = newY;
            transform.PositionZ = newZ;
        }

        isApplyingViewportDrag = false;
    }

    public void ApplyRotateFromSnapshots(
        IReadOnlyList<TransformDragSnapshot> snapshots,
        NumericsVector3 worldAxis,
        double totalDegrees)
    {
        if (!CanEditScene || snapshots.Count == 0)
        {
            return;
        }

        double effectiveDegrees = IsSnapEnabled ? Snap(totalDegrees, RotateSnapDegrees) : totalDegrees;
        float radians = (float)(effectiveDegrees * Math.PI / 180.0);
        System.Numerics.Quaternion worldTurn =
            System.Numerics.Quaternion.CreateFromAxisAngle(worldAxis, radians);

        isApplyingViewportDrag = true;
        foreach (TransformDragSnapshot snapshot in snapshots)
        {
            System.Numerics.Quaternion inverseParent =
                System.Numerics.Quaternion.Inverse(snapshot.ParentWorldRotation);
            System.Numerics.Quaternion localTurn = System.Numerics.Quaternion.Normalize(
                inverseParent * worldTurn * snapshot.ParentWorldRotation);
            System.Numerics.Quaternion updated = System.Numerics.Quaternion.Normalize(
                localTurn * snapshot.StartLocalRotation);
            Vector3 euler = Rotation.ToEulerDegrees(updated);
            TransformState transform = snapshot.Node.Transform;
            transform.RotationX = euler.X;
            transform.RotationY = euler.Y;
            transform.RotationZ = euler.Z;
        }

        isApplyingViewportDrag = false;
    }

    public void ApplyScaleFromSnapshots(
        IReadOnlyList<TransformDragSnapshot> snapshots,
        int axis,
        double scaleFactor)
    {
        if (!CanEditScene || snapshots.Count == 0)
        {
            return;
        }

        double clampedFactor = Math.Clamp(scaleFactor, 0.05, 100.0);
        isApplyingViewportDrag = true;
        foreach (TransformDragSnapshot snapshot in snapshots)
        {
            TransformState transform = snapshot.Node.Transform;
            if (axis < 0 || axis == 0)
            {
                double scaled = snapshot.StartLocalScale.X * clampedFactor;
                transform.ScaleX = IsSnapEnabled
                    ? Math.Max(Snap(scaled, ScaleSnapStep), ScaleSnapStep)
                    : Math.Max(scaled, 0.05);
            }

            if (axis < 0 || axis == 1)
            {
                double scaled = snapshot.StartLocalScale.Y * clampedFactor;
                transform.ScaleY = IsSnapEnabled
                    ? Math.Max(Snap(scaled, ScaleSnapStep), ScaleSnapStep)
                    : Math.Max(scaled, 0.05);
            }

            if (axis < 0 || axis == 2)
            {
                double scaled = snapshot.StartLocalScale.Z * clampedFactor;
                transform.ScaleZ = IsSnapEnabled
                    ? Math.Max(Snap(scaled, ScaleSnapStep), ScaleSnapStep)
                    : Math.Max(scaled, 0.05);
            }
        }

        isApplyingViewportDrag = false;
    }
}
