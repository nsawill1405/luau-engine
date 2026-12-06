using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Input;
using EngineKey = LuauEngine.Runtime.Key;

namespace LuauEngine.Editor.Views;

public partial class MainWindow : Window
{
    private const double PlayTimerMilliseconds = 16.0;
    private const double MaximumPlayFrameSeconds = 0.1;
    private const double SteamPollMilliseconds = 100.0;

    private readonly EditorShortcutRouter shortcutRouter;
    private readonly DispatcherTimer playTimer;
    private readonly DispatcherTimer steamTimer;
    private readonly Stopwatch playStopwatch = new();
    private MainWindowViewModel? viewModel;

    public MainWindow()
    {
        InitializeComponent();
        EditorShortcuts shortcuts = EditorShortcuts.ForCurrentPlatform();
        shortcutRouter = new EditorShortcutRouter(shortcuts);
        AddHandler(KeyDownEvent, OnTunnelKeyDown, RoutingStrategies.Tunnel);
        Closing += OnClosing;
        Deactivated += OnDeactivated;

        playTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(PlayTimerMilliseconds) };
        playTimer.Tick += OnPlayTimerTick;

        // Steam callbacks need pumping in edit mode too so accepted invites reach the editor
        steamTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(SteamPollMilliseconds) };
        steamTimer.Tick += (_, _) => viewModel?.PollSteam();
        steamTimer.Start();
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
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainWindowViewModel.IsPlaying))
        {
            return;
        }

        bool playing = viewModel?.IsPlaying == true;
        if (playing)
        {
            playStopwatch.Restart();
            playTimer.Start();
            return;
        }

        playTimer.Stop();
        playStopwatch.Reset();
    }

    private void OnPlayTimerTick(object? sender, EventArgs e)
    {
        if (viewModel is null || !viewModel.IsPlaying)
        {
            return;
        }

        double elapsedSeconds = playStopwatch.Elapsed.TotalSeconds;
        playStopwatch.Restart();
        double clampedSeconds = Math.Min(elapsedSeconds, MaximumPlayFrameSeconds);
        if (clampedSeconds <= 0.0)
        {
            return;
        }

        viewModel.AdvancePlay(clampedSeconds);
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        viewModel?.ReleasePlayInput();
    }

    private void OnTunnelKeyDown(object? sender, KeyEventArgs e)
    {
        if (viewModel is null || viewModel.IsPlaying || viewModel.IsDiscardConfirmationVisible)
        {
            return;
        }

        bool isTextInputFocused = FocusManager?.GetFocusedElement() is TextBox;
        ICommand? command = shortcutRouter.ResolveBeforeFocusedControl(e, viewModel, isTextInputFocused);
        if (command is null)
        {
            return;
        }

        e.Handled = true;
        if (command.CanExecute(null))
        {
            command.Execute(null);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (e.Handled || viewModel is null || viewModel.IsDiscardConfirmationVisible)
        {
            return;
        }

        if (viewModel.IsPlaying)
        {
            EngineKey engineKey = AvaloniaInputMapper.MapKey(e.Key);
            if (engineKey != EngineKey.Unknown)
            {
                viewModel.PlayKeyDown(engineKey);
                e.Handled = true;
            }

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

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);

        if (viewModel is null || !viewModel.IsPlaying)
        {
            return;
        }

        EngineKey engineKey = AvaloniaInputMapper.MapKey(e.Key);
        if (engineKey != EngineKey.Unknown)
        {
            viewModel.PlayKeyUp(engineKey);
            e.Handled = true;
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
            return;
        }

        steamTimer.Stop();
        DockWorkspace.CloseAllFloatingWindows();
        viewModel.ShutdownSteam();
    }

    private void OnCloseConfirmed(object? sender, EventArgs e)
    {
        Close();
    }
}
