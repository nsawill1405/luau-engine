using System.Windows.Input;
using Avalonia.Input;
using LuauEngine.Editor.Core.ViewModels;

namespace LuauEngine.Editor.Input;

public sealed class EditorShortcutRouter
{
    private readonly EditorShortcuts shortcuts;

    public EditorShortcutRouter(EditorShortcuts shortcuts)
    {
        ArgumentNullException.ThrowIfNull(shortcuts);
        this.shortcuts = shortcuts;
    }

    public ICommand? Resolve(KeyEventArgs keyEvent, MainWindowViewModel viewModel, bool isTextInputFocused)
    {
        ArgumentNullException.ThrowIfNull(keyEvent);
        ArgumentNullException.ThrowIfNull(viewModel);

        if (MatchesAny(shortcuts.Undo, keyEvent))
        {
            return viewModel.UndoCommand;
        }

        if (MatchesAny(shortcuts.Redo, keyEvent))
        {
            return viewModel.RedoCommand;
        }

        if (shortcuts.SaveScene.Matches(keyEvent))
        {
            return viewModel.SaveSceneCommand;
        }

        if (shortcuts.SaveSceneAs.Matches(keyEvent))
        {
            return viewModel.SaveSceneAsCommand;
        }

        if (shortcuts.NewScene.Matches(keyEvent))
        {
            return viewModel.NewSceneCommand;
        }

        if (shortcuts.OpenScene.Matches(keyEvent))
        {
            return viewModel.OpenSceneCommand;
        }

        if (shortcuts.Duplicate.Matches(keyEvent))
        {
            return viewModel.DuplicateSelectionCommand;
        }

        bool isDeleteKey = MatchesAny(shortcuts.Delete, keyEvent);
        if (isDeleteKey && !isTextInputFocused)
        {
            return viewModel.DeleteSelectionCommand;
        }

        return null;
    }

    private static bool MatchesAny(IReadOnlyList<KeyGesture> gestures, KeyEventArgs keyEvent)
    {
        foreach (KeyGesture gesture in gestures)
        {
            if (gesture.Matches(keyEvent))
            {
                return true;
            }
        }

        return false;
    }
}
