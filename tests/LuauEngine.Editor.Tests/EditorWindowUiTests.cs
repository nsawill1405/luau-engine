using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Views;
using Xunit;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class EditorWindowUiTests
{
    private const int WindowWidth = 1280;
    private const int WindowHeight = 800;
    private const int MinimumDistinctColors = 16;

    [AvaloniaFact]
    public void MainWindowRendersNonBlankFrameOfRequestedSize()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);

        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using WriteableBitmap? frame = window.CaptureRenderedFrame();

        Assert.NotNull(frame);
        Assert.Equal(WindowWidth, frame.PixelSize.Width);
        Assert.Equal(WindowHeight, frame.PixelSize.Height);
        int distinctColors = FramePixels.CountDistinctColors(frame);
        Assert.True(distinctColors >= MinimumDistinctColors, "Frame had only " + distinctColors + " colors.");
        window.Close();
    }

    [AvaloniaFact]
    public void OutlinerShowsMainSceneWithStarterChildren()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);

        HierarchyPanel hierarchy = window.GetVisualDescendants().OfType<HierarchyPanel>().Single();
        TreeView tree = hierarchy.GetVisualDescendants().OfType<TreeView>().Single();
        TreeViewItem rootItem = Assert.IsType<TreeViewItem>(tree.ContainerFromIndex(0));
        List<string> rootTexts = ReadTexts(rootItem);
        List<TreeViewItem> childItems = rootItem.GetRealizedContainers().OfType<TreeViewItem>().ToList();

        Assert.Contains(SceneNode.SceneRootName, rootTexts);
        Assert.Equal(5, childItems.Count);
        Assert.Contains("Main Camera", ReadTexts(childItems[0]));
        Assert.Contains("HUD", ReadTexts(childItems[4]));
        window.Close();
    }

    [AvaloniaFact]
    public void InspectorNameBoxRenamesSelectedNodeOnLostFocus()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        SceneNode camera = viewModel.RootNodes[0].Children[0];
        viewModel.SelectedNode = camera;
        Dispatcher.UIThread.RunJobs();

        InspectorPanel inspector = window.GetVisualDescendants().OfType<InspectorPanel>().Single();
        List<TextBox> textBoxes = inspector.GetVisualDescendants().OfType<TextBox>().ToList();
        TextBox nameBox = textBoxes[0];
        TextBox positionXBox = textBoxes[1];
        nameBox.Focus();
        nameBox.Text = "Renamed Camera";
        positionXBox.Focus();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Renamed Camera", camera.Name);
        Assert.Equal("Renamed Camera", camera.RequireSceneObject().Name);
        Assert.True(viewModel.IsDirty);
        Assert.EndsWith(" •", window.Title);
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }


    [AvaloniaFact]
    public void SettingsOverlayOpensAndShowsPersistedSections()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);

        viewModel.OpenSettingsCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        List<string> texts = window.GetVisualDescendants()
            .OfType<TextBlock>()
            .Select(textBlock => textBlock.Text)
            .Where(text => text is not null)
            .Cast<string>()
            .ToList();
        Assert.True(viewModel.IsSettingsOpen);
        Assert.Contains("Editor Settings", texts);
        Assert.Contains("Viewport Camera", texts);
        Assert.Contains("Snapping", texts);
        Assert.Contains("Assets and Viewport", texts);
        window.Close();
    }

    [AvaloniaFact]
    public void AssetsTabShowsEmptyStateOutsideProject()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        TabControl tabs = window.GetVisualDescendants().OfType<TabControl>().Single();
        tabs.SelectedIndex = 1;
        Dispatcher.UIThread.RunJobs();

        List<string> texts = window.GetVisualDescendants()
            .OfType<TextBlock>()
            .Select(textBlock => textBlock.Text)
            .Where(text => text is not null)
            .Cast<string>()
            .ToList();

        Assert.Contains(
            "No project. Save the scene inside a folder with an assets/ directory.",
            texts);
        window.Close();
    }

    private static List<string> ReadTexts(TreeViewItem item)
    {
        List<string> texts = new();
        foreach (TextBlock textBlock in item.GetVisualDescendants().OfType<TextBlock>())
        {
            if (textBlock.Text is not null)
            {
                texts.Add(textBlock.Text);
            }
        }

        return texts;
    }
}
