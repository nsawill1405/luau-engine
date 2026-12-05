using Avalonia.Controls;
using LuauEngine.Editor.Input;

namespace LuauEngine.Editor.Views;

public partial class EditorMenuBar : UserControl
{
    public EditorMenuBar()
    {
        InitializeComponent();
        ShowShortcutGestures(EditorShortcuts.ForCurrentPlatform());
    }

    private void JoinButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs args)
    {
        if (DataContext is LuauEngine.Editor.Core.ViewModels.MainWindowViewModel viewModel)
        {
            viewModel.OpenJoinDialogCommand.Execute(null);
        }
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
