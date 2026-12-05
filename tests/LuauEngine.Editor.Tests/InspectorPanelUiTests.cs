using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Headless;
using LuauEngine.Editor.Views;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class InspectorPanelUiTests
{
    private const int WindowWidth = 1280;
    private const int WindowHeight = 900;

    [AvaloniaFact]
    public async Task InspectorRendersCameraAndRigidbodyFields()
    {
        using TempSceneFile sceneFile = new();
        File.WriteAllText(sceneFile.Path, SceneSerializer.Serialize(InspectorTestScene.Create()));
        string outputDirectory = Path.Combine(RepositoryRoot(), "artifacts", "inspector");
        string cameraPng = Path.Combine(outputDirectory, "inspector-camera.png");
        string rigidbodyPng = Path.Combine(outputDirectory, "inspector-rigidbody.png");

        EditorSnapshot cameraSnapshot = await EditorWindowCapture.CaptureAsync(
            sceneFile.Path,
            WindowWidth,
            WindowHeight,
            cameraPng,
            viewModel => InspectorTestScene.Select(viewModel, InspectorTestScene.CameraName));
        EditorSnapshot rigidbodySnapshot = await EditorWindowCapture.CaptureAsync(
            sceneFile.Path,
            WindowWidth,
            WindowHeight,
            rigidbodyPng,
            viewModel => InspectorTestScene.Select(viewModel, InspectorTestScene.CrateName));

        Assert.True(new FileInfo(cameraPng).Length > 0);
        Assert.True(new FileInfo(rigidbodyPng).Length > 0);
        Assert.Equal(WindowWidth, cameraSnapshot.Width);
        Assert.DoesNotContain(cameraSnapshot.RecentConsoleMessages, IsError);
        Assert.DoesNotContain(rigidbodySnapshot.RecentConsoleMessages, IsError);
    }

    [AvaloniaFact]
    public async Task FieldTextBoxCommitsOnEnterAndRemoveButtonRemovesTheComponent()
    {
        using TempSceneFile sceneFile = new();
        MainWindowViewModel viewModel = await InspectorTestScene.OpenAsync(sceneFile);
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        InspectorTestScene.Select(viewModel, InspectorTestScene.CrateName);
        Dispatcher.UIThread.RunJobs();
        InspectorPanel inspector = window.GetVisualDescendants().OfType<InspectorPanel>().Single();
        List<string> labels = inspector.GetVisualDescendants()
            .OfType<TextBlock>()
            .Select(text => text.Text ?? string.Empty)
            .ToList();
        Assert.Contains("Mass", labels);
        Assert.Contains("Use gravity", labels);
        Assert.Contains("Collides with", labels);
        Assert.NotEmpty(inspector.GetVisualDescendants().OfType<CheckBox>());
        Assert.NotEmpty(inspector.GetVisualDescendants().OfType<ComboBox>());

        ComponentFieldViewModel mass = InspectorTestScene.Field(
            viewModel,
            "Rigidbody",
            nameof(RigidbodyComponent.Mass));
        TextBox massBox = inspector.GetVisualDescendants().OfType<TextBox>().First(box => box.DataContext == mass);
        massBox.Focus();
        massBox.Text = "3.5";
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Dispatcher.UIThread.RunJobs();
        SceneObject crate = viewModel.Document.Objects.First(
            candidate => candidate.Name == InspectorTestScene.CrateName);
        Assert.Equal(3.5, crate.GetComponent<RigidbodyComponent>()!.Mass);

        InspectorTestScene.Select(viewModel, "Speaker");
        Dispatcher.UIThread.RunJobs();
        Button removeButton = inspector.GetVisualDescendants().OfType<Button>()
            .Single(button => button.IsVisible && button.Classes.Contains("removeComponent"));
        removeButton.Command!.Execute(removeButton.CommandParameter);
        Dispatcher.UIThread.RunJobs();
        SceneObject speaker = viewModel.Document.Objects.First(candidate => candidate.Name == "Speaker");
        Assert.Null(speaker.GetComponent<AudioSourceComponent>());
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    private static bool IsError(string message)
    {
        return message.StartsWith("Error", StringComparison.Ordinal);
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
