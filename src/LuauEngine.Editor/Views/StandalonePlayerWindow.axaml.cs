using System.ComponentModel;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Input;
using EngineKey = LuauEngine.Runtime.Key;

namespace LuauEngine.Editor.Views;

// the exported-game shell: just the viewport and the play loop, no editor chrome at all
public partial class StandalonePlayerWindow : Window
{
    private const double PlayTimerMilliseconds = 16.0;
    private const double MaximumPlayFrameSeconds = 0.1;

    private readonly DispatcherTimer playTimer;
    private readonly Stopwatch playStopwatch = new();
    private MainWindowViewModel? viewModel;

    public StandalonePlayerWindow()
    {
        InitializeComponent();
        Closing += OnClosing;
        Deactivated += OnDeactivated;

        playTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(PlayTimerMilliseconds) };
        playTimer.Tick += OnPlayTimerTick;
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        viewModel = DataContext as MainWindowViewModel;
        if (viewModel is not null)
        {
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
            if (viewModel.IsPlaying)
            {
                playStopwatch.Restart();
                playTimer.Start();
            }
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainWindowViewModel.IsPlaying))
        {
            return;
        }

        if (viewModel?.IsPlaying == true)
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
        if (clampedSeconds > 0.0)
        {
            viewModel.AdvancePlay(clampedSeconds);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (e.Handled || viewModel is null || !viewModel.IsPlaying)
        {
            return;
        }

        EngineKey engineKey = AvaloniaInputMapper.MapKey(e.Key);
        if (engineKey != EngineKey.Unknown)
        {
            viewModel.PlayKeyDown(engineKey);
            e.Handled = true;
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

    private void OnDeactivated(object? sender, EventArgs e)
    {
        viewModel?.ReleasePlayInput();
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        playTimer.Stop();
        if (viewModel is not null)
        {
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            viewModel.ShutdownSteam();
        }
    }
}
