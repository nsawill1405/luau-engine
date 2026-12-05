using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Input;
using LuauEngine.Editor.Views;
using Xunit;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class EditorShortcutUiTests
{
    private const int WindowWidth = 1280;
    private const int WindowHeight = 800;
    private const int StarterObjectCount = 5;

    [AvaloniaFact]
    public void UndoShortcutRevertsInspectorRename()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        viewModel.SelectedNode = viewModel.RootNodes[0].Children[0];
        Dispatcher.UIThread.RunJobs();
        List<TextBox> textBoxes = ReadInspectorTextBoxes(window);
        textBoxes[0].Focus();
        textBoxes[0].Text = "Renamed Camera";
        textBoxes[1].Focus();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Renamed Camera", viewModel.RootNodes[0].Children[0].Name);

        HeadlessKeyboard.Press(window, Shortcuts().Undo[0], PhysicalKey.Z);

        Assert.Equal("Main Camera", viewModel.RootNodes[0].Children[0].Name);
        Assert.Contains("Main Camera", ReadOutlinerTexts(window));
        Assert.DoesNotContain("Renamed Camera", ReadOutlinerTexts(window));
        Assert.Equal("Main Camera", ReadInspectorTextBoxes(window)[0].Text);
        Assert.False(viewModel.IsDirty);
        window.Close();
    }

    [AvaloniaFact]
    public void UndoShortcutInsideNameBoxCommitsThenRevertsTypedText()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        viewModel.SelectedNode = viewModel.RootNodes[0].Children[0];
        Dispatcher.UIThread.RunJobs();
        TextBox nameBox = ReadInspectorTextBoxes(window)[0];
        nameBox.Focus();
        nameBox.Text = "Typed Name";

        HeadlessKeyboard.Press(window, Shortcuts().Undo[0], PhysicalKey.Z);

        Assert.Equal("Main Camera", viewModel.RootNodes[0].Children[0].Name);
        Assert.Equal("Redo Rename Main Camera", viewModel.RedoMenuText);
        window.Close();
    }

    [AvaloniaFact]
    public void RedoAndDuplicateShortcutsRunCommands()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        viewModel.SelectedNode = viewModel.RootNodes[0].Children[3];
        EditorShortcuts shortcuts = Shortcuts();

        HeadlessKeyboard.Press(window, shortcuts.Duplicate, PhysicalKey.D);
        Assert.Equal(StarterObjectCount + 1, viewModel.EntityCount);

        HeadlessKeyboard.Press(window, shortcuts.Undo[0], PhysicalKey.Z);
        Assert.Equal(StarterObjectCount, viewModel.EntityCount);

        HeadlessKeyboard.Press(window, shortcuts.Redo[0], PhysicalKeyFor(shortcuts.Redo[0]));
        Assert.Equal(StarterObjectCount + 1, viewModel.EntityCount);
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    [AvaloniaFact]
    public void DeleteKeyIsIgnoredWhileTypingInTextBox()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        viewModel.SelectedNode = viewModel.RootNodes[0].Children[3];
        Dispatcher.UIThread.RunJobs();
        KeyGesture deleteGesture = new(Key.Delete);
        ReadInspectorTextBoxes(window)[1].Focus();

        HeadlessKeyboard.Press(window, deleteGesture, PhysicalKey.Delete);
        Assert.Equal(StarterObjectCount, viewModel.EntityCount);

        TreeView tree = window.GetVisualDescendants().OfType<TreeView>().Single();
        TreeViewItem rootItem = Assert.IsType<TreeViewItem>(tree.ContainerFromIndex(0));
        TreeViewItem playerItem = rootItem.GetRealizedContainers().OfType<TreeViewItem>().ElementAt(3);
        Assert.True(playerItem.Focus());
        HeadlessKeyboard.Press(window, deleteGesture, PhysicalKey.Delete);
        Assert.Equal(StarterObjectCount - 1, viewModel.EntityCount);
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    private static EditorShortcuts Shortcuts()
    {
        return EditorShortcuts.ForCurrentPlatform();
    }

    private static PhysicalKey PhysicalKeyFor(KeyGesture gesture)
    {
        if (gesture.Key == Key.Y)
        {
            return PhysicalKey.Y;
        }

        return PhysicalKey.Z;
    }

    private static List<TextBox> ReadInspectorTextBoxes(MainWindow window)
    {
        InspectorPanel inspector = window.GetVisualDescendants().OfType<InspectorPanel>().Single();
        return inspector.GetVisualDescendants().OfType<TextBox>().ToList();
    }

    private static List<string> ReadOutlinerTexts(MainWindow window)
    {
        HierarchyPanel hierarchy = window.GetVisualDescendants().OfType<HierarchyPanel>().Single();
        List<string> texts = new();
        foreach (TextBlock textBlock in hierarchy.GetVisualDescendants().OfType<TextBlock>())
        {
            if (textBlock.Text is not null)
            {
                texts.Add(textBlock.Text);
            }
        }

        return texts;
    }
}
