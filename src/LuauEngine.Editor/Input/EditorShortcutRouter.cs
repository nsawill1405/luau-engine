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

    // the outliner tree treats alt+arrows as plain arrow navigation and handles them itself, so these are
    // resolved while the key tunnels down, before the focused control sees it. inside a text box alt+arrows
    // move the caret, so they are left alone there
    public ICommand? ResolveBeforeFocusedControl(
        KeyEventArgs keyEvent,
        MainWindowViewModel viewModel,
        bool isTextInputFocused)
    {
        ArgumentNullException.ThrowIfNull(keyEvent);
        ArgumentNullException.ThrowIfNull(viewModel);

        if (isTextInputFocused)
        {
            return null;
        }

        if (shortcuts.MoveUp.Matches(keyEvent))
        {
            return viewModel.MoveSelectionUpCommand;
        }

        if (shortcuts.MoveDown.Matches(keyEvent))
        {
            return viewModel.MoveSelectionDownCommand;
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
