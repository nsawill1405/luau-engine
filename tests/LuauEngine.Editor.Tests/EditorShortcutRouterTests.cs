using System.Windows.Input;
using Avalonia.Input;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Input;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class EditorShortcutRouterTests
{
    [Fact]
    public void MacStyleShortcutsUseCommandKey()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        EditorShortcutRouter router = new(new EditorShortcuts(KeyModifiers.Meta));
        KeyModifiers commandShift = KeyModifiers.Meta | KeyModifiers.Shift;

        Assert.Same(viewModel.UndoCommand, Resolve(router, viewModel, Key.Z, KeyModifiers.Meta));
        Assert.Same(viewModel.RedoCommand, Resolve(router, viewModel, Key.Z, commandShift));
        Assert.Null(Resolve(router, viewModel, Key.Y, KeyModifiers.Meta));
        Assert.Null(Resolve(router, viewModel, Key.Z, KeyModifiers.Control));
        Assert.Same(viewModel.SaveSceneCommand, Resolve(router, viewModel, Key.S, KeyModifiers.Meta));
        Assert.Same(viewModel.SaveSceneAsCommand, Resolve(router, viewModel, Key.S, commandShift));
        Assert.Same(viewModel.NewSceneCommand, Resolve(router, viewModel, Key.N, KeyModifiers.Meta));
        Assert.Same(viewModel.OpenSceneCommand, Resolve(router, viewModel, Key.O, KeyModifiers.Meta));
        Assert.Same(viewModel.DuplicateSelectionCommand, Resolve(router, viewModel, Key.D, KeyModifiers.Meta));
    }

    [Fact]
    public void ControlStyleShortcutsAcceptBothRedoGestures()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        EditorShortcutRouter router = new(new EditorShortcuts(KeyModifiers.Control));
        KeyModifiers controlShift = KeyModifiers.Control | KeyModifiers.Shift;

        Assert.Same(viewModel.UndoCommand, Resolve(router, viewModel, Key.Z, KeyModifiers.Control));
        Assert.Same(viewModel.RedoCommand, Resolve(router, viewModel, Key.Y, KeyModifiers.Control));
        Assert.Same(viewModel.RedoCommand, Resolve(router, viewModel, Key.Z, controlShift));
        Assert.Null(Resolve(router, viewModel, Key.Z, KeyModifiers.Meta));
    }

    [Fact]
    public void DeleteKeysOnlyDeleteOutsideTextInput()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        EditorShortcutRouter router = new(new EditorShortcuts(KeyModifiers.Meta));

        ICommand? deleteOutside = router.Resolve(CreateKeyEvent(Key.Delete, KeyModifiers.None), viewModel, false);
        ICommand? backOutside = router.Resolve(CreateKeyEvent(Key.Back, KeyModifiers.None), viewModel, false);
        ICommand? deleteInside = router.Resolve(CreateKeyEvent(Key.Delete, KeyModifiers.None), viewModel, true);
        ICommand? undoInside = router.Resolve(CreateKeyEvent(Key.Z, KeyModifiers.Meta), viewModel, true);

        Assert.Same(viewModel.DeleteSelectionCommand, deleteOutside);
        Assert.Same(viewModel.DeleteSelectionCommand, backOutside);
        Assert.Null(deleteInside);
        Assert.Same(viewModel.UndoCommand, undoInside);
    }

    [Fact]
    public void AltArrowsMoveTheSelectionOnlyOutsideTextInput()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        EditorShortcutRouter router = new(new EditorShortcuts(KeyModifiers.Meta));

        KeyEventArgs altUp = CreateKeyEvent(Key.Up, KeyModifiers.Alt);
        KeyEventArgs altDown = CreateKeyEvent(Key.Down, KeyModifiers.Alt);
        KeyEventArgs plainUp = CreateKeyEvent(Key.Up, KeyModifiers.None);

        Assert.Same(viewModel.MoveSelectionUpCommand, router.ResolveBeforeFocusedControl(altUp, viewModel, false));
        Assert.Same(viewModel.MoveSelectionDownCommand, router.ResolveBeforeFocusedControl(altDown, viewModel, false));
        Assert.Null(router.ResolveBeforeFocusedControl(altUp, viewModel, true));
        Assert.Null(router.ResolveBeforeFocusedControl(plainUp, viewModel, false));
        Assert.Null(router.Resolve(altUp, viewModel, false));
    }

    private static ICommand? Resolve(
        EditorShortcutRouter router,
        MainWindowViewModel viewModel,
        Key key,
        KeyModifiers modifiers)
    {
        KeyEventArgs keyEvent = CreateKeyEvent(key, modifiers);
        return router.Resolve(keyEvent, viewModel, false);
    }

    private static KeyEventArgs CreateKeyEvent(Key key, KeyModifiers modifiers)
    {
        return new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = key,
            KeyModifiers = modifiers
        };
    }
}
