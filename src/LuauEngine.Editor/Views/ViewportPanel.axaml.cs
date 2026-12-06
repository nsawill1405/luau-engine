using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Services;
using LuauEngine.Rendering;

namespace LuauEngine.Editor.Views;

// camera input lives in ViewportPanel.CameraInput.cs, play mode pointer forwarding in ViewportPanel.PlayInput.cs,
// and the interactive top-right XYZ orientation compass in ViewportPanel.OrientationGizmo.cs
public partial class ViewportPanel : UserControl
{
    private const double MillisecondsPerSecond = 1000.0;
    private const double MinimumFrameDeltaSeconds = 0.001;
    private const double MaximumFrameDeltaSeconds = 0.1;
    private const double StatsUpdateIntervalSeconds = 0.12;
    private const double StatsSmoothingAlpha = 0.15;

    private readonly FrameBitmapWriter bitmapWriter = new();
    private readonly Stopwatch frameLoopStopwatch = new();
    private ViewportRenderSession? session;
    private int lastRenderCacheGeneration;
    private MainWindowViewModel? viewModel;
    private bool isAttached;
    private bool sessionDisposePending;
    private bool renderQueued;
    private bool rendererFailed;
    private bool frameLoopRunning;
    private double smoothedFrameIntervalSeconds = 1.0 / 60.0;
    private double smoothedRenderMilliseconds;
    private double statsRefreshAccumulator;

    public ViewportPanel()
    {
        InitializeComponent();
        InitialiseToolInput();
        InitialiseGizmos();
        InitialiseSceneGizmos();
        InitialiseScreenGuiOverlay();
        InitialiseMarquee();
        InitialiseOrientationGizmo();
    }

    private static bool IsDesktopRuntime =>
        Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        isAttached = true;

        // a dock layout rebuild reattaches within the same ui turn, so the pending teardown never runs
        sessionDisposePending = false;
        UpdateOrientationGizmo();
        StartFrameLoopIfDesktop();
        QueueRender();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        isAttached = false;
        frameLoopRunning = false;
        frameLoopStopwatch.Reset();
        ResetSmoothCameraState();

        // defer the metal teardown to the end of the ui turn: layout rebuilds reattach the panel
        // synchronously and cancel it, while a real removal (window close) lets it run
        sessionDisposePending = true;
        Dispatcher.UIThread.Post(TearDownSessionIfStillDetached, DispatcherPriority.Background);
        base.OnDetachedFromVisualTree(e);
    }

    private void TearDownSessionIfStillDetached()
    {
        if (!sessionDisposePending)
        {
            return;
        }

        sessionDisposePending = false;
        session?.Dispose();
        session = null;
        RendererFrameImage.Source = null;
        bitmapWriter.Dispose();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (viewModel is not null)
        {
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        viewModel = DataContext as MainWindowViewModel;
        if (viewModel is not null)
        {
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        ReportPlayViewportSize();
        UpdateOrientationGizmo();
        QueueRender();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        ReportPlayViewportSize();
        QueueRender();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        bool sceneChanged = e.PropertyName == nameof(MainWindowViewModel.SceneVersion)
            || e.PropertyName == nameof(MainWindowViewModel.SelectedNode)
            || e.PropertyName == nameof(MainWindowViewModel.ActiveTool);
        bool viewChanged = e.PropertyName == nameof(MainWindowViewModel.ViewVersion);
        bool playChanged = e.PropertyName == nameof(MainWindowViewModel.PlayFrame)
            || e.PropertyName == nameof(MainWindowViewModel.IsPlaying);
        if (sceneChanged || viewChanged || playChanged)
        {
            QueueRender();
        }
    }

    // continuous vsync-locked render loop on desktop so the viewport repaints every frame,
    // smooth camera motion stays silky, and FPS/ms stays live even when the camera is still
    private void StartFrameLoopIfDesktop()
    {
        if (!IsDesktopRuntime || frameLoopRunning)
        {
            return;
        }

        frameLoopRunning = true;
        frameLoopStopwatch.Restart();
        ScheduleNextAnimationFrame();
    }

    private void ScheduleNextAnimationFrame()
    {
        TopLevel? topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is not null && isAttached && frameLoopRunning)
        {
            topLevel.RequestAnimationFrame(OnAnimationFrame);
        }
    }

    private void OnAnimationFrame(TimeSpan _)
    {
        if (!isAttached || !frameLoopRunning)
        {
            return;
        }

        ScheduleNextAnimationFrame();

        double elapsedSeconds = frameLoopStopwatch.Elapsed.TotalSeconds;
        frameLoopStopwatch.Restart();
        double deltaSeconds = Math.Clamp(elapsedSeconds, MinimumFrameDeltaSeconds, MaximumFrameDeltaSeconds);

        AdvanceSmoothCamera(deltaSeconds);
        UpdateSceneGizmos();
        UpdateGizmos();
        UpdateScreenGuiOverlay();
        UpdateOrientationGizmo();
        double? renderMilliseconds = RenderNow();
        UpdateLiveFrameStats(deltaSeconds, renderMilliseconds);
    }

    // several edits in one dispatcher pass, like a drag or an undo, collapse into one render
    private void QueueRender()
    {
        UpdateSceneGizmos();
        UpdateGizmos();
        UpdateScreenGuiOverlay();
        UpdateOrientationGizmo();
        if (frameLoopRunning || renderQueued)
        {
            return;
        }

        renderQueued = true;
        Dispatcher.UIThread.Post(() => RenderNow(), DispatcherPriority.Background);
    }

    private double? RenderNow()
    {
        renderQueued = false;
        if (!isAttached || viewModel is null || rendererFailed)
        {
            return null;
        }

        // headless sessions have no desktop lifetime and may have no gpu, so skip the live renderer
        if (!IsDesktopRuntime)
        {
            RendererFrameImage.IsVisible = false;
            return null;
        }

        PixelSize renderSize = CurrentRenderSize();
        if (renderSize.Width <= 0 || renderSize.Height <= 0)
        {
            return null;
        }

        try
        {
            session ??= new ViewportRenderSession(renderSize.Width, renderSize.Height);
            if (viewModel.RenderCacheGeneration != lastRenderCacheGeneration)
            {
                lastRenderCacheGeneration = viewModel.RenderCacheGeneration;
                session.InvalidateAssetCaches();
            }

            ViewportFrame frame;
            if (viewModel.IsPlaying && viewModel.PlayWorld is not null)
            {
                // play mode draws the live world through the scene camera with no grid
                frame = session.Render(
                    viewModel.PlayWorld,
                    viewModel.ProjectAssets,
                    overrideCamera: null,
                    renderSize.Width,
                    renderSize.Height,
                    drawGrid: false,
                    viewModel.PlayHud);
            }
            else
            {
                RenderCamera? overrideCamera = ChooseOverrideCamera(viewModel, renderSize);
                frame = session.Render(
                    viewModel.Document,
                    viewModel.ProjectAssets,
                    overrideCamera,
                    renderSize.Width,
                    renderSize.Height,
                    viewModel.ShowOverlays,
                    viewModel.ShowScreenGuiPreview);
            }

            bitmapWriter.Present(frame.Frame, RendererFrameImage);
            ShowRenderStatus(frame);
            return frame.RenderMilliseconds;
        }
        catch (RendererUnavailableException exception)
        {
            ShowRendererFailure(exception);
            return null;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            // scene or asset problems such as a parent cycle or a broken mesh; the next edit tries again
            ShowStatus("Scene could not be drawn: " + exception.Message);
            return null;
        }
    }

    private void UpdateLiveFrameStats(double frameDeltaSeconds, double? renderMilliseconds)
    {
        smoothedFrameIntervalSeconds +=
            (frameDeltaSeconds - smoothedFrameIntervalSeconds) * StatsSmoothingAlpha;
        if (renderMilliseconds is not null)
        {
            if (smoothedRenderMilliseconds <= 0.0)
            {
                smoothedRenderMilliseconds = renderMilliseconds.Value;
            }
            else
            {
                smoothedRenderMilliseconds +=
                    (renderMilliseconds.Value - smoothedRenderMilliseconds) * StatsSmoothingAlpha;
            }
        }

        statsRefreshAccumulator += frameDeltaSeconds;
        if (statsRefreshAccumulator < StatsUpdateIntervalSeconds)
        {
            return;
        }

        statsRefreshAccumulator = 0.0;
        double framesPerSecond = 1.0 / Math.Max(smoothedFrameIntervalSeconds, MinimumFrameDeltaSeconds);
        double displayMilliseconds = smoothedRenderMilliseconds > 0.0
            ? smoothedRenderMilliseconds
            : smoothedFrameIntervalSeconds * MillisecondsPerSecond;
        FramesPerSecondText.Text = framesPerSecond.ToString("0", CultureInfo.InvariantCulture) + " FPS";
        FrameTimeText.Text = displayMilliseconds.ToString("0.0", CultureInfo.InvariantCulture) + " ms";
    }

    // null lets the extractor use the scene's own camera
    private static RenderCamera? ChooseOverrideCamera(MainWindowViewModel viewModel, PixelSize renderSize)
    {
        if (viewModel.UseSceneCamera)
        {
            return null;
        }

        return viewModel.EditorCamera.ToViewportCamera(renderSize.Width, renderSize.Height);
    }

    private PixelSize CurrentRenderSize()
    {
        double scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0;
        int width = (int)Math.Round(Bounds.Width * scaling);
        int height = (int)Math.Round(Bounds.Height * scaling);
        int clampedWidth = Math.Min(width, SceneImageExporter.MaximumSize);
        int clampedHeight = Math.Min(height, SceneImageExporter.MaximumSize);
        return new PixelSize(clampedWidth, clampedHeight);
    }

    private void ShowRenderStatus(ViewportFrame frame)
    {
        RendererStatusText.IsVisible = false;
        RendererFrameImage.IsVisible = true;

        int warningCount = frame.Warnings.Count;
        bool hasWarnings = warningCount > 0;
        RenderWarningSeparator.IsVisible = hasWarnings;
        RenderWarningText.IsVisible = hasWarnings;
        RenderWarningText.Text = warningCount == 1 ? "1 render warning" : warningCount + " render warnings";
        ToolTip.SetTip(RenderWarningText, string.Join(Environment.NewLine, frame.Warnings));
    }

    private void ShowRendererFailure(Exception exception)
    {
        rendererFailed = true;
        session?.Dispose();
        session = null;
        RendererFrameImage.IsVisible = false;
        ShowStatus("Renderer unavailable: " + exception.Message);
    }

    private void ShowStatus(string message)
    {
        RendererStatusText.Text = message;
        RendererStatusText.IsVisible = true;
    }
}
