using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SceneFileViewModelTests
{
    [Fact]
    public async Task SaveWritesSceneThatRoundTrips()
    {
        using TempSceneFile file = new();
        FakeSceneFileDialog dialog = new() { SavePath = file.Path };
        MainWindowViewModel viewModel = new(dialog);
        viewModel.SelectedNode = viewModel.RootNodes[0].Children[2];
        viewModel.AddNodeCommand.Execute("Empty");
        viewModel.SelectedNode = viewModel.RootNodes[0].Children[2];
        viewModel.DuplicateSelectionCommand.Execute(null);
        viewModel.SelectedNode!.Transform.PositionX = 6.0;

        await viewModel.SaveSceneCommand.ExecuteAsync(null);

        SceneDocument saved = SceneSerializer.Deserialize(File.ReadAllText(file.Path));
        AssertSameScene(viewModel.Document, saved);
        Assert.Equal(1, dialog.SavePromptCount);
        Assert.Equal("Untitled.scene", dialog.LastSuggestedName);
        Assert.False(viewModel.IsDirty);
        Assert.Equal(Path.GetFileName(file.Path), viewModel.SceneFileName);
        Assert.Equal(Path.GetFileName(file.Path), viewModel.SceneFileStatusText);
    }

    [Fact]
    public async Task SceneFileLaunchArgumentOpensThatScene()
    {
        using TempSceneFile file = new();
        FakeSceneFileDialog dialog = new() { SavePath = file.Path };
        MainWindowViewModel writer = new(dialog);
        writer.RootNodes[0].Children[0].Name = "Launch Camera";
        await writer.SaveSceneCommand.ExecuteAsync(null);

        MainWindowViewModel launched = new(new FakeSceneFileDialog());
        launched.HandleLaunchArguments(new[] { file.Path });

        Assert.Equal("Launch Camera", launched.Document.Objects[0].Name);
        Assert.Equal(Path.GetFileName(file.Path), launched.SceneFileName);
        Assert.False(launched.IsDirty);
    }

    [Fact]
    public async Task SaveWithExistingPathDoesNotPrompt()
    {
        using TempSceneFile file = new();
        FakeSceneFileDialog dialog = new() { SavePath = file.Path };
        MainWindowViewModel viewModel = new(dialog);
        await viewModel.SaveSceneCommand.ExecuteAsync(null);
        viewModel.RootNodes[0].Children[0].Name = "Renamed Camera";

        await viewModel.SaveSceneCommand.ExecuteAsync(null);

        Assert.Equal(1, dialog.SavePromptCount);
        Assert.False(viewModel.IsDirty);
        SceneDocument saved = SceneSerializer.Deserialize(File.ReadAllText(file.Path));
        Assert.Equal("Renamed Camera", saved.Objects[0].Name);
    }

    [Fact]
    public async Task SaveAsAlwaysPrompts()
    {
        using TempSceneFile firstFile = new();
        using TempSceneFile secondFile = new();
        FakeSceneFileDialog dialog = new() { SavePath = firstFile.Path };
        MainWindowViewModel viewModel = new(dialog);
        await viewModel.SaveSceneCommand.ExecuteAsync(null);
        dialog.SavePath = secondFile.Path;

        await viewModel.SaveSceneAsCommand.ExecuteAsync(null);

        Assert.Equal(2, dialog.SavePromptCount);
        Assert.Equal(Path.GetFileName(firstFile.Path), dialog.LastSuggestedName);
        Assert.True(File.Exists(secondFile.Path));
        Assert.Equal(Path.GetFileName(secondFile.Path), viewModel.SceneFileName);
    }

    [Fact]
    public async Task CancelledSaveIsANoOp()
    {
        FakeSceneFileDialog dialog = new() { SavePath = null };
        MainWindowViewModel viewModel = new(dialog);
        viewModel.AddNodeCommand.Execute("Mesh");
        int consoleCount = viewModel.ConsoleEntries.Count;

        await viewModel.SaveSceneCommand.ExecuteAsync(null);

        Assert.Equal(1, dialog.SavePromptCount);
        Assert.True(viewModel.IsDirty);
        Assert.Equal("Untitled", viewModel.SceneFileName);
        Assert.Equal(consoleCount, viewModel.ConsoleEntries.Count);
    }

    [Fact]
    public async Task OpenValidFileReplacesSceneAndClearsDirty()
    {
        using TempSceneFile file = new();
        SceneDocument document = new();
        SceneObject parent = document.CreateObject("Arena");
        parent.AddComponent(new TransformComponent { Position = new Vector3(1.0, 2.0, 3.0) });
        SceneObject child = document.CreateObject("Spawn", parent.Id);
        child.AddComponent(new TransformComponent());
        child.AddComponent(new CameraComponent());
        File.WriteAllText(file.Path, SceneSerializer.Serialize(document));
        FakeSceneFileDialog dialog = new() { OpenPath = file.Path };
        MainWindowViewModel viewModel = new(dialog);

        await viewModel.OpenSceneCommand.ExecuteAsync(null);

        SceneNode root = viewModel.RootNodes[0];
        Assert.Single(viewModel.RootNodes);
        Assert.Equal(root, viewModel.SelectedNode);
        Assert.Equal("Arena", Assert.Single(root.Children).Name);
        Assert.Equal(3.0, root.Children[0].Transform.PositionZ);
        Assert.Equal(SceneNodeKind.Camera, Assert.Single(root.Children[0].Children).Kind);
        Assert.Equal(2, viewModel.EntityCount);
        Assert.False(viewModel.IsDirty);
        Assert.Equal(Path.GetFileName(file.Path), viewModel.SceneFileName);
    }

    [Fact]
    public async Task OpenInvalidFileLogsErrorAndKeepsScene()
    {
        using TempSceneFile file = new();
        File.WriteAllText(file.Path, "{ \"formatVersion\": 99, \"objects\": [] }");
        FakeSceneFileDialog dialog = new() { OpenPath = file.Path };
        MainWindowViewModel viewModel = new(dialog);
        SceneDocument originalDocument = viewModel.Document;
        SceneNode originalRoot = viewModel.RootNodes[0];

        await viewModel.OpenSceneCommand.ExecuteAsync(null);

        EditorConsoleEntry lastEntry = viewModel.ConsoleEntries[^1];
        Assert.Equal(EditorConsoleSeverity.Error, lastEntry.Severity);
        Assert.Contains("Unsupported scene format version", lastEntry.Message);
        Assert.Same(originalDocument, viewModel.Document);
        Assert.Same(originalRoot, viewModel.RootNodes[0]);
        Assert.False(viewModel.IsDirty);
        Assert.Equal("Untitled", viewModel.SceneFileName);
    }

    [Fact]
    public async Task OpenInvalidFileKeepsDirtyFlag()
    {
        using TempSceneFile file = new();
        File.WriteAllText(file.Path, "not json");
        FakeSceneFileDialog dialog = new() { OpenPath = file.Path };
        MainWindowViewModel viewModel = new(dialog);
        viewModel.AddNodeCommand.Execute("Mesh");
        await viewModel.OpenSceneCommand.ExecuteAsync(null);

        await viewModel.ConfirmDiscardCommand.ExecuteAsync(null);

        Assert.Equal(EditorConsoleSeverity.Error, viewModel.ConsoleEntries[^1].Severity);
        Assert.True(viewModel.IsDirty);
        Assert.Equal(6, viewModel.EntityCount);
    }

    [Fact]
    public async Task OpenMissingFileLogsError()
    {
        using TempSceneFile file = new();
        FakeSceneFileDialog dialog = new() { OpenPath = file.Path };
        MainWindowViewModel viewModel = new(dialog);

        await viewModel.OpenSceneCommand.ExecuteAsync(null);

        Assert.Equal(EditorConsoleSeverity.Error, viewModel.ConsoleEntries[^1].Severity);
        Assert.Equal(5, viewModel.EntityCount);
    }

    [Fact]
    public async Task OpenAddsMissingTransformsAndMarksDirty()
    {
        using TempSceneFile file = new();
        SceneDocument document = new();
        document.CreateObject("Bare");
        File.WriteAllText(file.Path, SceneSerializer.Serialize(document));
        FakeSceneFileDialog dialog = new() { OpenPath = file.Path };
        MainWindowViewModel viewModel = new(dialog);

        await viewModel.OpenSceneCommand.ExecuteAsync(null);

        SceneObject loaded = Assert.Single(viewModel.Document.Objects);
        Assert.NotNull(loaded.GetComponent<TransformComponent>());
        Assert.True(viewModel.IsDirty);
        Assert.Contains("default Transform", viewModel.ConsoleEntries[^1].Message);
    }

    [Fact]
    public async Task OpenWhenDirtyAsksForConfirmationFirst()
    {
        FakeSceneFileDialog dialog = new() { OpenPath = null };
        MainWindowViewModel viewModel = new(dialog);
        viewModel.AddNodeCommand.Execute("Mesh");

        await viewModel.OpenSceneCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsDiscardConfirmationVisible);
        Assert.Equal(0, dialog.OpenPromptCount);

        await viewModel.ConfirmDiscardCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsDiscardConfirmationVisible);
        Assert.Equal(1, dialog.OpenPromptCount);
        Assert.Equal(6, viewModel.EntityCount);
    }

    private static void AssertSameScene(SceneDocument expected, SceneDocument actual)
    {
        Assert.Equal(expected.Objects.Count, actual.Objects.Count);
        for (int index = 0; index < expected.Objects.Count; index++)
        {
            SceneObject expectedObject = expected.Objects[index];
            SceneObject actualObject = actual.Objects[index];
            Assert.Equal(expectedObject.Id, actualObject.Id);
            Assert.Equal(expectedObject.Name, actualObject.Name);
            Assert.Equal(expectedObject.ParentId, actualObject.ParentId);

            TransformComponent expectedTransform = expectedObject.GetComponent<TransformComponent>()!;
            TransformComponent actualTransform = actualObject.GetComponent<TransformComponent>()!;
            Assert.Equal(expectedTransform.Position, actualTransform.Position);
            Assert.Equal(expectedTransform.RotationDegrees, actualTransform.RotationDegrees);
            Assert.Equal(expectedTransform.Scale, actualTransform.Scale);
            Assert.Equal(expectedObject.Components.Count, actualObject.Components.Count);
        }
    }
}
