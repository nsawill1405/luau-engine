using System.Collections.ObjectModel;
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
    // snapping steps in world units and degrees; the toolbar boxes edit them at runtime
    public const double DefaultSnapMoveStep = 0.5;
    public const double DefaultSnapRotateDegrees = 15.0;
    public const double SnapScaleStep = 0.1;

    // extra objects gathered with ctrl+click; they follow the primary selection for drags and deletion
    public ObservableCollection<SceneNode> AdditionalSelection { get; } = new();

    [ObservableProperty]
    private bool isSnapEnabled;

    [ObservableProperty]
    private double moveSnapStep = DefaultSnapMoveStep;

    [ObservableProperty]
    private double rotateSnapDegrees = DefaultSnapRotateDegrees;

    [ObservableProperty]
    private bool showOverlays = true;

    [RelayCommand]
    private void ToggleSnap()
    {
        IsSnapEnabled = !IsSnapEnabled;
    }

    [RelayCommand]
    private void TogglePlayDiagnostics()
    {
        ShowPlayDiagnostics = !ShowPlayDiagnostics;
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
            if (IsScreenGuiOnlyObject(sceneObject))
            {
                continue;
            }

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

    // left click in the viewport: select what is hit, or the scene root when nothing is.
    // additive (ctrl+click) toggles the hit object in the extra selection instead
    public void SelectAt(double x, double y, double viewportWidth, double viewportHeight, bool additive = false)
    {
        if (!CanEditScene)
        {
            return;
        }

        SceneNode? hit = PickNodeAt(x, y, viewportWidth, viewportHeight);
        if (!additive)
        {
            AdditionalSelection.Clear();
            SelectedNode = hit ?? (RootNodes.Count > 0 ? RootNodes[0] : null);
            return;
        }

        if (hit is null || hit == SelectedNode || hit.IsSceneRoot)
        {
            return;
        }

        if (AdditionalSelection.Contains(hit))
        {
            AdditionalSelection.Remove(hit);
        }
        else if (!IsAncestorOf(hit, SelectedNode) && !IsAncestorOf(SelectedNode, hit))
        {
            AdditionalSelection.Add(hit);
        }
    }

    // selecting both a parent and its child would move the child twice, so nested picks are refused.
    // the tree has no parent pointers, so the walk climbs with the same lookup the tree edits use
    private bool IsAncestorOf(SceneNode? possibleAncestor, SceneNode? node)
    {
        if (possibleAncestor is null || node is null || RootNodes.Count == 0)
        {
            return false;
        }

        SceneNode? current = FindParent(RootNodes[0], node);
        while (current is not null)
        {
            if (current == possibleAncestor)
            {
                return true;
            }

            if (current.IsSceneRoot)
            {
                break;
            }

            current = FindParent(RootNodes[0], current);
        }

        return false;
    }

    // the primary selection plus every ctrl+clicked extra, skipping anything the play session owns
    public IEnumerable<SceneNode> AllSelectedNodes()
    {
        if (SelectedNode is not null && !SelectedNode.IsSceneRoot)
        {
            yield return SelectedNode;
        }

        foreach (SceneNode extra in AdditionalSelection)
        {
            if (!extra.IsSceneRoot && extra != SelectedNode)
            {
                yield return extra;
            }
        }
    }

    // a move drag slides every selected object by the same world delta
    public void MoveSelectionBy(NumericsVector3 worldDelta)
    {
        if (!CanEditScene)
        {
            return;
        }

        isApplyingViewportDrag = true;
        foreach (SceneNode node in AllSelectedNodes())
        {
            TransformState transform = node.Transform;
            double newX = transform.PositionX + worldDelta.X;
            double newY = transform.PositionY + worldDelta.Y;
            double newZ = transform.PositionZ + worldDelta.Z;
            if (IsSnapEnabled)
            {
                newX = Snap(newX, MoveSnapStep);
                newY = Snap(newY, MoveSnapStep);
                newZ = Snap(newZ, MoveSnapStep);
            }

            transform.PositionX = newX;
            transform.PositionY = newY;
            transform.PositionZ = newZ;
        }

        isApplyingViewportDrag = false;
    }

    // a rotate drag turns every selected object around its own Y like a turntable
    public void RotateSelectionBy(double deltaYawDegrees)
    {
        if (!CanEditScene)
        {
            return;
        }

        isApplyingViewportDrag = true;
        foreach (SceneNode node in AllSelectedNodes())
        {
            double newYaw = node.Transform.RotationY + deltaYawDegrees;
            if (IsSnapEnabled)
            {
                newYaw = Snap(newYaw, RotateSnapDegrees);
            }

            node.Transform.RotationY = newYaw;
        }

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

    // rotates the selection about the ring's world-space axis: the quaternion is turned
    // first and decomposed back to euler, so ring drags track the mouse at any orientation
    // instead of only when the other two angles happen to be zero
    public void RotateSelectionAroundAxis(int axis, double deltaDegrees, NumericsVector3 worldAxis)
    {
        if (!CanEditScene)
        {
            return;
        }

        isApplyingViewportDrag = true;
        foreach (SceneNode node in AllSelectedNodes())
        {
            TransformState transform = node.Transform;
            if (IsSnapEnabled)
            {
                // snapping stays in euler space: rotate first, then round the dominant axis
                double currentAxis = axis switch
                {
                    0 => transform.RotationX,
                    1 => transform.RotationY,
                    _ => transform.RotationZ,
                };
                double snapped = Snap(currentAxis + deltaDegrees, RotateSnapDegrees);
                deltaDegrees = snapped - currentAxis;
            }

            System.Numerics.Quaternion current = LuauEngine.Scene.Rotation.FromEulerDegrees(
                new LuauEngine.Scene.Vector3(transform.RotationX, transform.RotationY, transform.RotationZ));
            float radians = (float)(deltaDegrees * Math.PI / 180.0);
            System.Numerics.Quaternion turn = System.Numerics.Quaternion.CreateFromAxisAngle(worldAxis, radians);
            System.Numerics.Quaternion updated = System.Numerics.Quaternion.Normalize(turn * current);
            LuauEngine.Scene.Vector3 euler = LuauEngine.Scene.Rotation.ToEulerDegrees(updated);
            transform.RotationX = euler.X;
            transform.RotationY = euler.Y;
            transform.RotationZ = euler.Z;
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
