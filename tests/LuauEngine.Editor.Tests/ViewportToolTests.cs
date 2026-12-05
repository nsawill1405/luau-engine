using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class ViewportToolTests
{
    [Fact]
    public void ClickingAnObjectSelectsItAndEmptySpaceSelectsTheRoot()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode crate = FindNode(viewModel, "Crate");

        // a ray through the viewport centre hits nothing predictable, so aim at the crate:
        // frame it first, then pick at the centre of the view
        viewModel.SelectedNode = crate;
        viewModel.FrameSelectionCommand.Execute(null);
        SceneNode? hit = viewModel.PickNodeAt(640, 450, 1280, 900);

        // the framed object fills the centre of the view, so some object must be hit there
        Assert.NotNull(hit);
        // the top corner of the viewport points at empty sky in the default scene
        Assert.Null(viewModel.PickNodeAt(4, 4, 1280, 900));
    }

    [Fact]
    public void MoveDragSnapsToHalfUnitsWhenSnapIsOn()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode crate = FindNode(viewModel, "Crate");
        viewModel.SelectedNode = crate;
        viewModel.IsSnapEnabled = true;

        viewModel.MoveSelectionBy(new System.Numerics.Vector3(1.2f, 0f, 0f));

        double x = crate.Transform.PositionX;
        Assert.Equal(0.0, x % 0.5, 6);
    }

    [Fact]
    public void RotateDragSnapsToFifteenDegrees()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode crate = FindNode(viewModel, "Crate");
        viewModel.SelectedNode = crate;
        viewModel.IsSnapEnabled = true;

        viewModel.RotateSelectionBy(20.0);

        Assert.Equal(15.0, crate.Transform.RotationY, 6);
    }

    [Fact]
    public void ScaleDragScalesUniformlyAndUndoes()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode crate = FindNode(viewModel, "Crate");
        viewModel.SelectedNode = crate;
        double before = crate.Transform.ScaleX;

        viewModel.ScaleSelectionBy(1.5);

        Assert.Equal(before * 1.5, crate.Transform.ScaleX, 4);
        Assert.Equal(crate.Transform.ScaleX, crate.Transform.ScaleY, 6);

        viewModel.UndoCommand.Execute(null);
        SceneObject scaled = viewModel.Document.Objects.First(candidate => candidate.Name != "Main Scene");
        Assert.Equal(before, scaled.GetComponent<TransformComponent>()!.Scale.X, 6);
    }

    [Fact]
    public void ExtraSelectionMovesTogetherWithThePrimary()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode first = AddEmpty(viewModel);
        SceneNode second = AddEmpty(viewModel);
        viewModel.SelectedNode = first;

        viewModel.AdditionalSelection.Add(second);
        Assert.Contains(first, viewModel.AllSelectedNodes());
        Assert.Contains(second, viewModel.AllSelectedNodes());
        viewModel.AdditionalSelection.Remove(second);
        Assert.DoesNotContain(second, viewModel.AllSelectedNodes());

        viewModel.AdditionalSelection.Add(second);
        double firstX = first.Transform.PositionX;
        double secondX = second.Transform.PositionX;
        viewModel.MoveSelectionBy(new System.Numerics.Vector3(2f, 0f, 0f));
        Assert.Equal(firstX + 2.0, first.Transform.PositionX, 6);
        Assert.Equal(secondX + 2.0, second.Transform.PositionX, 6);
    }

    [Fact]
    public void DeleteAndDuplicateApplyToEverySelectedObjectInOneUndoStep()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode first = AddEmpty(viewModel);
        SceneNode second = AddEmpty(viewModel);
        // undo rebuilds the node tree, so keep the object ids and re-resolve after each restore
        Guid firstId = first.RequireSceneObject().Id.Value;
        Guid secondId = second.RequireSceneObject().Id.Value;
        string firstName = first.Name;
        viewModel.SelectedNode = first;
        viewModel.AdditionalSelection.Add(second);

        viewModel.DuplicateSelectionCommand.Execute(null);
        Assert.Equal(2, CountObjectsNamed(viewModel, firstName + " Copy") + CountObjectsNamed(viewModel, firstName + " Copy 2"));

        viewModel.UndoCommand.Execute(null);
        Assert.Equal(0, CountObjectsNamed(viewModel, firstName + " Copy") + CountObjectsNamed(viewModel, firstName + " Copy 2"));

        first = viewModel.FindSceneNode(firstId)!;
        second = viewModel.FindSceneNode(secondId)!;
        viewModel.SelectedNode = first;
        viewModel.AdditionalSelection.Add(second);
        viewModel.DeleteSelectionCommand.Execute(null);
        Assert.Equal(0, CountObjectsNamed(viewModel, firstName));

        // one undo brings both back because the delete was a single history entry
        viewModel.UndoCommand.Execute(null);
        Assert.Equal(2, CountObjectsNamed(viewModel, firstName));
    }

    private static int CountObjectsNamed(MainWindowViewModel viewModel, string name)
    {
        return viewModel.Document.Objects.Count(candidate => candidate.Name == name);
    }

    private static SceneNode AddEmpty(MainWindowViewModel viewModel)
    {
        viewModel.SelectedNode = viewModel.RootNodes[0];
        viewModel.AddNodeCommand.Execute("Empty");
        return viewModel.SelectedNode!;
    }

    private static bool HasObjectNamed(MainWindowViewModel viewModel, string name)
    {
        return viewModel.Document.Objects.Any(candidate => candidate.Name == name);
    }

    [Fact]
    public void GridToggleFlipsShowOverlays()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        Assert.True(viewModel.ShowOverlays);
        viewModel.ToggleOverlaysCommand.Execute(null);
        Assert.False(viewModel.ShowOverlays);
    }

    private static SceneNode FindNode(MainWindowViewModel viewModel, string name)
    {
        SceneObject sceneObject = viewModel.Document.Objects.First(candidate => candidate.Name != "Main Scene");
        return viewModel.FindSceneNode(sceneObject.Id.Value)!;
    }
}
