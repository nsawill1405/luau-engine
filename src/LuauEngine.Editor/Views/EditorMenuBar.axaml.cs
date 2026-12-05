using Avalonia.Controls;
using Avalonia.Interactivity;
using LuauEngine.Editor.Input;

namespace LuauEngine.Editor.Views;

public partial class EditorMenuBar : UserControl
{
    public EditorMenuBar()
    {
        InitializeComponent();
        ShowShortcutGestures(EditorShortcuts.ForCurrentPlatform());
    }

    private void JoinButton_Click(object? sender, RoutedEventArgs args)
    {
        if (DataContext is LuauEngine.Editor.Core.ViewModels.MainWindowViewModel viewModel)
        {
            viewModel.OpenJoinDialogCommand.Execute(null);
        }
    }

    private void RibbonTab_Click(object? sender, RoutedEventArgs args)
    {
        if (sender is not Button clicked || clicked.Tag is not string tabName)
        {
            return;
        }

        SetActiveTab(HomeTabButton, HomeRibbon, tabName == "Home");
        SetActiveTab(ModelTabButton, ModelRibbon, tabName == "Model");
        SetActiveTab(UiTabButton, UiRibbon, tabName == "UI");
        SetActiveTab(ScriptTabButton, ScriptRibbon, tabName == "Script");
        SetActiveTab(NetworkTabButton, NetworkRibbon, tabName == "Network");
        SetActiveTab(ViewTabButton, ViewRibbon, tabName == "View");
    }

    private static void SetActiveTab(Button tabButton, Control ribbonContent, bool isActive)
    {
        tabButton.Classes.Set("tabActive", isActive);
        ribbonContent.IsVisible = isActive;
    }

    // input gestures on menu items are display only, MainWindow routes the actual keys
    private void ShowShortcutGestures(EditorShortcuts shortcuts)
    {
        NewSceneItem.InputGesture = shortcuts.NewScene;
        OpenSceneItem.InputGesture = shortcuts.OpenScene;
        SaveSceneItem.InputGesture = shortcuts.SaveScene;
        SaveSceneAsItem.InputGesture = shortcuts.SaveSceneAs;
        UndoItem.InputGesture = shortcuts.Undo[0];
        RedoItem.InputGesture = shortcuts.Redo[0];
        DuplicateItem.InputGesture = shortcuts.Duplicate;
        DeleteItem.InputGesture = shortcuts.Delete[0];
        MoveUpItem.InputGesture = shortcuts.MoveUp;
        MoveDownItem.InputGesture = shortcuts.MoveDown;
    }
}
