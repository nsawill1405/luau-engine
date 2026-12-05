using System.Numerics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Camera;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Rendering;
using LuauEngine.Scene;
using Matrix4x4 = System.Numerics.Matrix4x4;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GizmoSpaceText))]
    private bool useWorldSpace;

    [ObservableProperty]
    private bool showSceneGizmos = true;

    public string GizmoSpaceText => UseWorldSpace ? "World space" : "Local space";

    [RelayCommand]
    private void ToggleGizmoSpace()
    {
        UseWorldSpace = !UseWorldSpace;
        AdvanceViewVersion();
    }

    [RelayCommand]
    private void ToggleSceneGizmos()
    {
        ShowSceneGizmos = !ShowSceneGizmos;
        AdvanceViewVersion();
    }

    public int SelectNodesInScreenRect(
        double minX,
        double minY,
        double maxX,
        double maxY,
        double viewportWidth,
        double viewportHeight,
        bool additive = false)
    {
        if (!CanEditScene || viewportWidth <= 0.0 || viewportHeight <= 0.0)
        {
            return 0;
        }

        float aspectRatio = (float)(viewportWidth / viewportHeight);
        RenderCamera camera = EditorCamera.ToRenderCamera(
            aspectRatio,
            SceneRenderExtractor.DefaultNearClip,
            SceneRenderExtractor.DefaultFarClip);
        Matrix4x4 viewProjection = camera.View * camera.Projection;

        List<SceneNode> hits = new();
        foreach (SceneObject sceneObject in Document.Objects)
        {
            if (IsScreenGuiOnlyObject(sceneObject))
            {
                continue;
            }

            Matrix4x4 world = SceneFraming.WorldMatrix(Document, sceneObject);
            Vector4 clip = Vector4.Transform(new Vector4(world.Translation, 1f), viewProjection);
            if (clip.W <= 0.001f)
            {
                continue;
            }

            double screenX = ((clip.X / clip.W) + 1.0) * 0.5 * viewportWidth;
            double screenY = (1.0 - (clip.Y / clip.W)) * 0.5 * viewportHeight;
            bool inside = screenX >= minX && screenX <= maxX && screenY >= minY && screenY <= maxY;
            if (!inside)
            {
                continue;
            }

            SceneNode? node = FindSceneNode(sceneObject.Id.Value);
            if (node is not null && !node.IsSceneRoot)
            {
                hits.Add(node);
            }
        }

        if (!additive)
        {
            AdditionalSelection.Clear();
            if (hits.Count == 0)
            {
                SelectedNode = RootNodes.Count > 0 ? RootNodes[0] : null;
                return 0;
            }

            SelectedNode = hits[0];
            for (int index = 1; index < hits.Count; index += 1)
            {
                TryAddToAdditionalSelection(hits[index]);
            }

            return AllSelectedNodes().Count();
        }

        foreach (SceneNode hit in hits)
        {
            if (SelectedNode is null || SelectedNode.IsSceneRoot)
            {
                SelectedNode = hit;
            }
            else
            {
                TryAddToAdditionalSelection(hit);
            }
        }

        return AllSelectedNodes().Count();
    }

    private void TryAddToAdditionalSelection(SceneNode candidate)
    {
        if (candidate.IsSceneRoot || candidate == SelectedNode || AdditionalSelection.Contains(candidate))
        {
            return;
        }

        foreach (SceneNode existing in AllSelectedNodes())
        {
            if (IsAncestorOf(candidate, existing) || IsAncestorOf(existing, candidate))
            {
                return;
            }
        }

        AdditionalSelection.Add(candidate);
    }

    private static bool IsScreenGuiOnlyObject(SceneObject sceneObject)
    {
        bool hasGui = sceneObject.GetComponent<ScreenGuiComponent>() is not null
            || sceneObject.GetComponent<GuiElementComponent>() is not null;
        if (!hasGui)
        {
            return false;
        }

        bool hasWorldVisual = sceneObject.GetComponent<MeshRendererComponent>() is not null
            || sceneObject.GetComponent<SpriteRendererComponent>() is not null
            || sceneObject.GetComponent<CameraComponent>() is not null
            || sceneObject.GetComponent<LightComponent>() is not null;
        return !hasWorldVisual;
    }
}
