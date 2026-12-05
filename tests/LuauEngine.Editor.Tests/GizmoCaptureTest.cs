using Avalonia.Headless.XUnit;
using LuauEngine.Editor.Headless;
using Xunit;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class GizmoCaptureTest
{
    [AvaloniaFact]
    public async Task CaptureMoveAndRotateGizmos()
    {
        string outputDirectory = Path.Combine(RepositoryRoot(), "artifacts", "gizmos");
        using TempSceneFile sceneFile = new();
        File.WriteAllText(sceneFile.Path, LuauEngine.Scene.SceneSerializer.Serialize(InspectorTestScene.Create()));

        await EditorWindowCapture.CaptureAsync(
            sceneFile.Path,
            1280,
            900,
            Path.Combine(outputDirectory, "gizmo-move.png"),
            viewModel =>
            {
                InspectorTestScene.Select(viewModel, InspectorTestScene.CrateName);
                viewModel.SetToolCommand.Execute("Move");
            });
        await EditorWindowCapture.CaptureAsync(
            sceneFile.Path,
            1280,
            900,
            Path.Combine(outputDirectory, "gizmo-rotate.png"),
            viewModel =>
            {
                InspectorTestScene.Select(viewModel, InspectorTestScene.CrateName);
                viewModel.SetToolCommand.Execute("Rotate");
            });
        await EditorWindowCapture.CaptureAsync(
            sceneFile.Path,
            1280,
            900,
            Path.Combine(outputDirectory, "gizmo-scale.png"),
            viewModel =>
            {
                InspectorTestScene.Select(viewModel, InspectorTestScene.CrateName);
                viewModel.SetToolCommand.Execute("Scale");
            });

        Assert.True(new FileInfo(Path.Combine(outputDirectory, "gizmo-move.png")).Length > 0);
        Assert.True(new FileInfo(Path.Combine(outputDirectory, "gizmo-rotate.png")).Length > 0);
        Assert.True(new FileInfo(Path.Combine(outputDirectory, "gizmo-scale.png")).Length > 0);
    }

    private static string RepositoryRoot()
    {
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
    }
}
