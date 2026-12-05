using Avalonia.Headless.XUnit;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Headless;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class LayerMaskInspectorUiTests
{
    private const int WindowWidth = 1280;
    private const int WindowHeight = 1100;
    private const string CrateName = "Crate";

    [AvaloniaFact]
    public async Task InspectorShowsTheBoxColliderMaskEditorOpen()
    {
        using TempSceneFile sceneFile = new();
        File.WriteAllText(sceneFile.Path, SceneSerializer.Serialize(CreateColliderScene()));
        string outputPng = Path.Combine(RepositoryRoot(), "artifacts", "inspector2", "inspector-box-collider-mask.png");
        string summary = string.Empty;

        EditorSnapshot snapshot = await EditorWindowCapture.CaptureAsync(
            sceneFile.Path,
            WindowWidth,
            WindowHeight,
            outputPng,
            viewModel =>
            {
                InspectorTestScene.Select(viewModel, CrateName);
                ComponentFieldViewModel layer = InspectorTestScene.Field(
                    viewModel,
                    "Box Collider",
                    nameof(ColliderComponent.Layer));
                layer.SelectedOption = 2;
                LayerMaskEditorViewModel mask = InspectorTestScene.Field(
                    viewModel,
                    "Box Collider",
                    nameof(ColliderComponent.CollidesWith)).MaskEditor!;
                mask.SelectNoneCommand.Execute(null);
                mask.Layer(0).IsChecked = true;
                mask.Layer(1).IsChecked = true;
                mask.Layer(4).IsChecked = true;
                mask.IsExpanded = true;
                summary = mask.Summary;
            });

        Assert.True(new FileInfo(outputPng).Length > 0);
        Assert.Equal(WindowWidth, snapshot.Width);
        Assert.Equal("0, 1, 4", summary);
        Assert.DoesNotContain(snapshot.RecentConsoleMessages, IsWarningOrError);
    }

    // a lone static box collider keeps the open mask grid inside the window
    private static SceneDocument CreateColliderScene()
    {
        SceneDocument document = new();
        SceneObject crate = document.CreateObject(CrateName);
        crate.AddComponent(new TransformComponent());
        crate.AddComponent(new BoxColliderComponent());
        SceneValidator.Validate(document);
        return document;
    }

    private static bool IsWarningOrError(string message)
    {
        return message.StartsWith("Warning", StringComparison.Ordinal)
            || message.StartsWith("Error", StringComparison.Ordinal);
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "LuauEngine.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find LuauEngine.sln above " + AppContext.BaseDirectory + ".");
    }
}
