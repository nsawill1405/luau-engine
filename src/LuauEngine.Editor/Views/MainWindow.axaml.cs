using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Input;

namespace LuauEngine.Editor.Views;

public partial class MainWindow : Window
{
    private readonly EditorShortcutRouter shortcutRouter;
    private MainWindowViewModel? viewModel;

    public MainWindow()
    {
        InitializeComponent();
        EditorShortcuts shortcuts = EditorShortcuts.ForCurrentPlatform();
        shortcutRouter = new EditorShortcutRouter(shortcuts);
        Closing += OnClosing;
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (viewModel is not null)
        {
            viewModel.CloseConfirmed -= OnCloseConfirmed;
        }

        viewModel = DataContext as MainWindowViewModel;
        if (viewModel is not null)
        {
            viewModel.CloseConfirmed += OnCloseConfirmed;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (e.Handled || viewModel is null || viewModel.IsDiscardConfirmationVisible)
        {
            return;
        }

        TextBox? focusedTextBox = FocusManager?.GetFocusedElement() as TextBox;
        bool isTextInputFocused = focusedTextBox is not null;
        ICommand? command = shortcutRouter.Resolve(e, viewModel, isTextInputFocused);
        if (command is null)
        {
            return;
        }

        e.Handled = true;
        if (focusedTextBox is not null)
        {
            CommitPendingText(focusedTextBox);
        }

        if (command.CanExecute(null))
        {
            command.Execute(null);
        }
    }

    // the name box only writes back on lost focus, so a shortcut would otherwise miss the typed text
    private static void CommitPendingText(TextBox textBox)
    {
        BindingExpressionBase? binding = BindingOperations.GetBindingExpressionBase(textBox, TextBox.TextProperty);
        binding?.UpdateSource();
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (viewModel is null)
        {
            return;
        }

        bool canClose = viewModel.RequestClose();
        if (!canClose)
        {
            e.Cancel = true;
        }
    }

    private void OnCloseConfirmed(object? sender, EventArgs e)
    {
        Close();
    }
}
