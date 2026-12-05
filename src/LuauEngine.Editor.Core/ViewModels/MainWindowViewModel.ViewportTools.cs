using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Camera;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Editor.Core.ViewModels;

// viewport scene tools: click picking, move/rotate/scale drags, snap and overlay toggles.
// edits go through the node's transform state so undo coalescing and validation behave
// exactly as if the inspector had been used
public partial class MainWindowViewModel
{
    private bool isApplyingViewportDrag;
    // position snapping steps in world units, rotation snapping in degrees
    public const double SnapMoveStep = 0.5;
    public const double SnapRotateDegrees = 15.0;
    public const double SnapScaleStep = 0.1;

    [ObservableProperty]
    private bool isSnapEnabled;

    [ObservableProperty]
    private bool showOverlays = true;

    [RelayCommand]
    private void ToggleSnap()
    {
        IsSnapEnabled = !IsSnapEnabled;
    }

    [RelayCommand]
    private void ToggleOverlays()
    {
        ShowOverlays = !ShowOverlays;
        AdvanceViewVersion();
    }

    // picks the nearest object whose bounding sphere the viewport ray passes through
    public SceneNode? PickNodeAt(double x, double y, double viewportWidth, double viewportHeight)
    {
        Ray3 ray = EditorCamera.ScreenPointToRay(x, y, viewportWidth, viewportHeight);
        SceneObject? hitObject = null;
        double hitDistance = double.MaxValue;
        foreach (SceneObject sceneObject in Document.Objects)
        {
            System.Numerics.Matrix4x4 world = SceneFraming.WorldMatrix(Document, sceneObject);
            System.Numerics.Matrix4x4.Invert(world, out System.Numerics.Matrix4x4 inverseWorld);
            bool isRenderable = sceneObject.GetComponent<MeshRendererComponent>() is not null
                || sceneObject.GetComponent<SpriteRendererComponent>() is not null;
            double? hit;
            if (isRenderable)
            {
                hit = ray.HitUnitBox(inverseWorld);
            }
            else
            {
                // empties, cameras and lights have no surface, so pick them with a generous sphere
                FramingSphere sphere = new(world.Translation, SceneFraming.DefaultRadius);
                hit = ray.HitSphere(sphere.Center, sphere.Radius);
            }

            if (hit is null || hit.Value >= hitDistance)
            {
                continue;
            }

            hitObject = sceneObject;
            hitDistance = hit.Value;
        }

        if (hitObject is null)
        {
            return null;
        }

        return FindSceneNode(hitObject.Id.Value);
    }

    // left click in the viewport: select what is hit, or the scene root when nothing is
    public void SelectAt(double x, double y, double viewportWidth, double viewportHeight)
    {
        if (!CanEditScene)
        {
            return;
        }

        SceneNode? hit = PickNodeAt(x, y, viewportWidth, viewportHeight);
        SelectedNode = hit ?? (RootNodes.Count > 0 ? RootNodes[0] : null);
    }

    // a move drag slides the object along the horizontal plane at the height where it was grabbed
    public void MoveSelectionBy(NumericsVector3 worldDelta)
    {
        if (!CanEditScene || SelectedNode is null || SelectedNode.IsSceneRoot)
        {
            return;
        }

        TransformState transform = SelectedNode.Transform;
        double newX = transform.PositionX + worldDelta.X;
        double newY = transform.PositionY + worldDelta.Y;
        double newZ = transform.PositionZ + worldDelta.Z;
        if (IsSnapEnabled)
        {
            newX = Snap(newX, SnapMoveStep);
            newY = Snap(newY, SnapMoveStep);
            newZ = Snap(newZ, SnapMoveStep);
        }

        isApplyingViewportDrag = true;
        transform.PositionX = newX;
        transform.PositionY = newY;
        transform.PositionZ = newZ;
        isApplyingViewportDrag = false;
    }

    // a rotate drag turns the object around Y like a turntable
    public void RotateSelectionBy(double deltaYawDegrees)
    {
        if (!CanEditScene || SelectedNode is null || SelectedNode.IsSceneRoot)
        {
            return;
        }

        double newYaw = SelectedNode.Transform.RotationY + deltaYawDegrees;
        if (IsSnapEnabled)
        {
            newYaw = Snap(newYaw, SnapRotateDegrees);
        }

        isApplyingViewportDrag = true;
        SelectedNode.Transform.RotationY = newYaw;
        isApplyingViewportDrag = false;
    }

    // a scale drag scales uniformly from the drag's start scale
    public void ScaleSelectionBy(double factor)
    {
        if (!CanEditScene || SelectedNode is null || SelectedNode.IsSceneRoot || factor <= 0.0)
        {
            return;
        }

        TransformState transform = SelectedNode.Transform;
        double newX = transform.ScaleX * factor;
        double newY = transform.ScaleY * factor;
        double newZ = transform.ScaleZ * factor;
        if (IsSnapEnabled)
        {
            newX = Math.Max(Snap(newX, SnapScaleStep), SnapScaleStep);
            newY = Math.Max(Snap(newY, SnapScaleStep), SnapScaleStep);
            newZ = Math.Max(Snap(newZ, SnapScaleStep), SnapScaleStep);
        }

        isApplyingViewportDrag = true;
        transform.ScaleX = newX;
        transform.ScaleY = newY;
        transform.ScaleZ = newZ;
        isApplyingViewportDrag = false;
    }

    // axis-constrained variants used by gizmo drags; the delta already points along the axis
    public void MoveSelectionAlongAxis(NumericsVector3 worldDelta)
    {
        MoveSelectionBy(worldDelta);
    }

    public void RotateSelectionAroundAxis(int axis, double deltaDegrees)
    {
        if (!CanEditScene || SelectedNode is null || SelectedNode.IsSceneRoot)
        {
            return;
        }

        isApplyingViewportDrag = true;
        TransformState transform = SelectedNode.Transform;
        if (axis == 0)
        {
            double value = transform.RotationX + deltaDegrees;
            transform.RotationX = IsSnapEnabled ? Snap(value, SnapRotateDegrees) : value;
        }
        else if (axis == 1)
        {
            double value = transform.RotationY + deltaDegrees;
            transform.RotationY = IsSnapEnabled ? Snap(value, SnapRotateDegrees) : value;
        }
        else
        {
            double value = transform.RotationZ + deltaDegrees;
            transform.RotationZ = IsSnapEnabled ? Snap(value, SnapRotateDegrees) : value;
        }

        isApplyingViewportDrag = false;
    }

    public void ScaleSelectionAlongAxis(int axis, double factor)
    {
        if (!CanEditScene || SelectedNode is null || SelectedNode.IsSceneRoot || factor <= 0.0)
        {
            return;
        }

        isApplyingViewportDrag = true;
        TransformState transform = SelectedNode.Transform;
        if (axis == 0)
        {
            double value = transform.ScaleX * factor;
            transform.ScaleX = IsSnapEnabled ? Math.Max(Snap(value, SnapScaleStep), SnapScaleStep) : value;
        }
        else if (axis == 1)
        {
            double value = transform.ScaleY * factor;
            transform.ScaleY = IsSnapEnabled ? Math.Max(Snap(value, SnapScaleStep), SnapScaleStep) : value;
        }
        else
        {
            double value = transform.ScaleZ * factor;
            transform.ScaleZ = IsSnapEnabled ? Math.Max(Snap(value, SnapScaleStep), SnapScaleStep) : value;
        }

        isApplyingViewportDrag = false;
    }

    private static double Snap(double value, double step)
    {
        return Math.Round(value / step) * step;
    }
}
