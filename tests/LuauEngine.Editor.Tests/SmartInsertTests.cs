using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SmartInsertTests
{
    private const int StarterObjectCount = 5;
    private const int GroundIndex = 2;

    [Fact]
    public void ObjectTargetOffersObjectsAndFiltersByName()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode ground = Ground(viewModel);

        viewModel.OpenSmartInsertCommand.Execute(ground);

        Assert.True(viewModel.IsSmartInsertOpen);
        Assert.Same(ground, viewModel.SmartInsertTargetNode);
        Assert.Equal("Into \"Ground\"", viewModel.SmartInsertTargetName);
        Assert.Empty(viewModel.SmartInsertFilter);
        Assert.Contains(viewModel.FilteredSmartInsertOptions, option => option.Name == "Part");
        Assert.Contains(viewModel.FilteredSmartInsertOptions, option => option.Name == "Sprite");
        Assert.Contains(viewModel.FilteredSmartInsertOptions, option => option.Name == "Camera");
        Assert.Contains(viewModel.FilteredSmartInsertOptions, option => option.Name == "Directional Light");
        Assert.Contains(viewModel.FilteredSmartInsertOptions, option => option.Name == "Empty");
        Assert.Equal("ScreenGui", viewModel.FilteredSmartInsertOptions.Last().Name);

        viewModel.SmartInsertFilter = "par";

        SmartInsertOption only = Assert.Single(viewModel.FilteredSmartInsertOptions);
        Assert.Equal("Part", only.Name);
        Assert.Equal("Mesh", only.Kind);
    }

    [Fact]
    public void InsertingPartParentsUnderTargetSelectsItAndUndoesInOneStep()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode ground = Ground(viewModel);
        Guid groundId = ground.RequireSceneObject().Id.Value;
        viewModel.OpenSmartInsertCommand.Execute(ground);
        viewModel.SmartInsertFilter = "par";

        bool inserted = viewModel.InsertFirstFilteredOption();

        Assert.True(inserted);
        SceneNode insertedNode = viewModel.SelectedNode!;
        Assert.Equal(SceneNodeKind.Mesh, insertedNode.Kind);
        SceneObjectId meshParentId = insertedNode.RequireSceneObject().ParentId!.Value;
        Assert.Equal(groundId, meshParentId.Value);
        Assert.False(viewModel.IsSmartInsertOpen);
        Assert.Null(viewModel.SmartInsertTargetNode);
        Assert.Equal("Undo Add Mesh", viewModel.UndoMenuText);

        viewModel.UndoCommand.Execute(null);

        Assert.Equal(StarterObjectCount, viewModel.Document.Objects.Count);
        Assert.False(viewModel.UndoCommand.CanExecute(null));
    }

    [Fact]
    public void ScreenGuiTargetOffersOnlyUiElements()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.AddScreenGuiCommand.Execute(null);
        SceneNode screenGui = viewModel.SelectedNode!;

        viewModel.OpenSmartInsertCommand.Execute(screenGui);

        Assert.Equal(4, viewModel.FilteredSmartInsertOptions.Count);
        Assert.Contains(viewModel.FilteredSmartInsertOptions, option => option.Kind == "Frame");
        Assert.Contains(viewModel.FilteredSmartInsertOptions, option => option.Kind == "TextLabel");
        Assert.Contains(viewModel.FilteredSmartInsertOptions, option => option.Kind == "TextButton");
        Assert.Contains(viewModel.FilteredSmartInsertOptions, option => option.Kind == "ProgressBar");
        Assert.DoesNotContain(viewModel.FilteredSmartInsertOptions, option => option.Kind == "Mesh");
        Assert.DoesNotContain(viewModel.FilteredSmartInsertOptions, option => option.Kind == "ScreenGui");
        Assert.All(
            viewModel.FilteredSmartInsertOptions,
            option => Assert.Equal("2D/UI", option.Category));
    }

    [Fact]
    public void EnterFilterInsertsTextButtonUnderGuiElementParent()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.AddScreenGuiCommand.Execute(null);
        viewModel.AddGuiElementCommand.Execute("Frame");
        SceneNode frame = viewModel.SelectedNode!;
        Guid frameId = frame.RequireSceneObject().Id.Value;
        viewModel.OpenSmartInsertCommand.Execute(frame);
        viewModel.SmartInsertFilter = "textb";

        bool inserted = viewModel.InsertFirstFilteredOption();

        Assert.True(inserted);
        SceneNode insertedNode = viewModel.SelectedNode!;
        SceneObjectId parentId = insertedNode.RequireSceneObject().ParentId!.Value;
        Assert.Equal(frameId, parentId.Value);
        GuiElementComponent element = insertedNode.RequireSceneObject().GetComponent<GuiElementComponent>()!;
        Assert.Equal(GuiElementKind.TextButton, element.Kind);
        Assert.False(viewModel.IsSmartInsertOpen);
    }

    [Fact]
    public void CloseClearsTargetFilterAndOptions()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.OpenSmartInsertCommand.Execute(Ground(viewModel));
        viewModel.SmartInsertFilter = "part";

        viewModel.CloseSmartInsertCommand.Execute(null);

        Assert.False(viewModel.IsSmartInsertOpen);
        Assert.Null(viewModel.SmartInsertTargetNode);
        Assert.Empty(viewModel.SmartInsertTargetName);
        Assert.Empty(viewModel.SmartInsertFilter);
        Assert.Empty(viewModel.FilteredSmartInsertOptions);
    }

    [Fact]
    public void ScreenGuiOptionFollowsExistingTopLevelParenting()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode ground = Ground(viewModel);
        viewModel.OpenSmartInsertCommand.Execute(ground);
        SmartInsertOption screenGuiOption = viewModel.FilteredSmartInsertOptions
            .Single(option => option.Kind == "ScreenGui");

        viewModel.InsertSmartOptionCommand.Execute(screenGuiOption);

        SceneNode insertedNode = viewModel.SelectedNode!;
        Assert.Equal(SceneNodeKind.ScreenGui, insertedNode.Kind);
        Assert.Null(insertedNode.RequireSceneObject().ParentId);
        Assert.Contains(viewModel.RootNodes[0].Children, node => ReferenceEquals(node, insertedNode));
    }

    private static SceneNode Ground(MainWindowViewModel viewModel)
    {
        return viewModel.RootNodes[0].Children[GroundIndex];
    }
}
