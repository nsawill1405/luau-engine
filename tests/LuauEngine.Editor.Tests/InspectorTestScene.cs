using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Tests;

// one object per inspector-editable component so every field list can be reached from a single scene
internal static class InspectorTestScene
{
    public const string CameraName = "Camera";
    public const string CrateName = "Crate";
    public const string BallName = "Ball";
    public const string PillName = "Pill";
    public const string Crate2DName = "Crate 2D";
    public const string Disc2DName = "Disc 2D";

    public static SceneDocument Create()
    {
        SceneDocument document = new();
        AddObject(document, CameraName, new CameraComponent());
        AddObject(document, "Light", new LightComponent());
        AddObject(document, "Mesh", new MeshRendererComponent());
        AddObject(document, "Sprite", new SpriteRendererComponent());
        AddObject(document, "Script", new ScriptComponent());
        AddObject(document, "Replicated", new NetworkReplicationComponent());
        AddObject(document, CrateName, new RigidbodyComponent(), new BoxColliderComponent());
        AddObject(document, BallName, new SphereColliderComponent());
        AddObject(document, PillName, new CapsuleColliderComponent());
        AddObject(document, Crate2DName, new Rigidbody2DComponent(), new BoxCollider2DComponent());
        AddObject(document, Disc2DName, new CircleCollider2DComponent());
        AddObject(document, "Fountain", new ParticleEmitterComponent());
        AddObject(document, "Speaker", new AudioSourceComponent());
        AddObject(document, "Ears", new AudioListenerComponent());
        AddObject(document, "HUD", new ScreenGuiComponent());
        AddObject(document, "Title", new GuiElementComponent());
        SceneValidator.Validate(document);
        return document;
    }

    public static async Task<MainWindowViewModel> OpenAsync(TempSceneFile file)
    {
        SceneDocument document = Create();
        File.WriteAllText(file.Path, SceneSerializer.Serialize(document));
        FakeSceneFileDialog dialog = new() { OpenPath = file.Path };
        MainWindowViewModel viewModel = new(dialog);
        await viewModel.OpenSceneCommand.ExecuteAsync(null);
        return viewModel;
    }

    public static SceneNode Select(MainWindowViewModel viewModel, string objectName)
    {
        SceneNode node = viewModel.RootNodes[0].Children.First(child => child.Name == objectName);
        viewModel.SelectedNode = node;
        return node;
    }

    public static ComponentFieldViewModel Field(
        MainWindowViewModel viewModel,
        string componentName,
        string propertyName)
    {
        ComponentEditorViewModel editor = viewModel.FindComponentEditor(componentName);
        return editor.FindField(propertyName);
    }

    public static int WarningCount(MainWindowViewModel viewModel)
    {
        return viewModel.ConsoleEntries.Count(entry => entry.Severity == EditorConsoleSeverity.Warning);
    }

    public static string LastWarning(MainWindowViewModel viewModel)
    {
        return viewModel.ConsoleEntries.Last(entry => entry.Severity == EditorConsoleSeverity.Warning).Message;
    }

    private static void AddObject(SceneDocument document, string name, params EngineComponent[] components)
    {
        SceneObject sceneObject = document.CreateObject(name);
        sceneObject.AddComponent(new TransformComponent());
        foreach (EngineComponent component in components)
        {
            sceneObject.AddComponent(component);
        }
    }
}
