using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Views;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class AddComponentTests
{
    private const int WindowWidth = 1440;
    private const int WindowHeight = 900;

    [Fact]
    public void AddComponentAttachesSupportsUndoRedoAndValidatesScene()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.AddNodeCommand.Execute("Empty");
        SceneNode empty = viewModel.SelectedNode!;
        int versionBefore = viewModel.SceneVersion;

        bool added = viewModel.AddComponentById("light");

        Assert.True(added);
        Assert.NotNull(empty.RequireSceneObject().GetComponent<LightComponent>());
        Assert.Contains(viewModel.SelectedComponents, editor => editor.Name == "Light");
        Assert.True(viewModel.SceneVersion > versionBefore);
        Assert.Equal("Undo Add Light", viewModel.UndoMenuText);

        viewModel.UndoCommand.Execute(null);
        Assert.Null(viewModel.SelectedNode!.RequireSceneObject().GetComponent<LightComponent>());

        viewModel.RedoCommand.Execute(null);
        Assert.NotNull(viewModel.SelectedNode!.RequireSceneObject().GetComponent<LightComponent>());
    }

    [Fact]
    public void AddingRigidbodyAutomaticallyIncludesBoxCollider()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.AddNodeCommand.Execute("Empty");
        SceneNode empty = viewModel.SelectedNode!;

        bool added = viewModel.AddComponentById("rigidbody");

        Assert.True(added);
        SceneObject target = empty.RequireSceneObject();
        Assert.NotNull(target.GetComponent<RigidbodyComponent>());
        Assert.NotNull(target.GetComponent<BoxColliderComponent>());
        SceneValidator.Validate(viewModel.Document);
    }

    [Fact]
    public void AddingRigidbody2DAndNetworkPlayerAutoAttachRequiredCompanions()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.AddNodeCommand.Execute("Empty");
        SceneNode spriteObj = viewModel.SelectedNode!;

        Assert.True(viewModel.AddComponentById("rigidbody_2d"));
        Assert.NotNull(spriteObj.RequireSceneObject().GetComponent<Rigidbody2DComponent>());
        Assert.NotNull(spriteObj.RequireSceneObject().GetComponent<BoxCollider2DComponent>());

        Assert.True(viewModel.AddComponentById("network_player"));
        Assert.NotNull(spriteObj.RequireSceneObject().GetComponent<NetworkPlayerComponent>());
        Assert.NotNull(spriteObj.RequireSceneObject().GetComponent<NetworkReplicationComponent>());
        SceneValidator.Validate(viewModel.Document);
    }

    [Fact]
    public void IncompatibleComponentsAreMarkedUnavailableAndRejected()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.AddNodeCommand.Execute("Empty");
        Assert.True(viewModel.AddComponentById("box_collider"));

        viewModel.ToggleAddComponentPickerCommand.Execute(null);
        AddableComponentOption box2d = viewModel.FilteredAddableComponents.Single(o => o.Id == "box_collider_2d");
        AddableComponentOption sphere3d = viewModel.FilteredAddableComponents.Single(o => o.Id == "sphere_collider");
        AddableComponentOption box3d = viewModel.FilteredAddableComponents.Single(o => o.Id == "box_collider");

        Assert.False(box2d.IsAvailable);
        Assert.False(sphere3d.IsAvailable);
        Assert.False(box3d.IsAvailable);
        Assert.Equal("Added", box3d.StatusText);

        string beforeJson = SceneSerializer.Serialize(viewModel.Document);
        Assert.False(viewModel.AddComponentById("box_collider_2d"));
        Assert.Equal(beforeJson, SceneSerializer.Serialize(viewModel.Document));
    }

    [AvaloniaFact]
    public void InspectorAddComponentPickerFiltersAttachesAndRendersCleanly()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);

        viewModel.AddNodeCommand.Execute("Empty");
        Dispatcher.UIThread.RunJobs();

        InspectorPanel inspector = window.GetVisualDescendants().OfType<InspectorPanel>().Single();
        Button addButton = inspector.FindControl<Button>("AddComponentButton")!;
        addButton.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(viewModel.IsAddComponentPickerOpen);

        string outputDir = Path.Combine(FindRepositoryRoot(), "artifacts", "ui-verify");
        Directory.CreateDirectory(outputDir);
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using (WriteableBitmap? frame = window.CaptureRenderedFrame())
        {
            Assert.NotNull(frame);
            frame.Save(Path.Combine(outputDir, "add-component-picker.png"));
        }

        viewModel.AddComponentFilter = "audio source";
        Dispatcher.UIThread.RunJobs();
        AddableComponentOption audioOption = Assert.Single(viewModel.FilteredAddableComponents);
        viewModel.AddComponentCommand.Execute(audioOption);
        Dispatcher.UIThread.RunJobs();

        Assert.False(viewModel.IsAddComponentPickerOpen);
        Assert.NotNull(viewModel.SelectedNode!.RequireSceneObject().GetComponent<AudioSourceComponent>());

        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    private static string FindRepositoryRoot()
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

        throw new DirectoryNotFoundException("Could not find LuauEngine.sln.");
    }
}
