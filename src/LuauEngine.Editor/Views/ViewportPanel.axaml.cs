using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Services;
using LuauEngine.Rendering;

namespace LuauEngine.Editor.Views;

// camera input lives in ViewportPanel.CameraInput.cs, play mode pointer forwarding in ViewportPanel.PlayInput.cs
public partial class ViewportPanel : UserControl
{
    private const double MillisecondsPerSecond = 1000.0;

    private readonly FrameBitmapWriter bitmapWriter = new();
    private ViewportRenderSession? session;
    private MainWindowViewModel? viewModel;
    private bool isAttached;
    private bool renderQueued;
    private bool rendererFailed;

    public ViewportPanel()
    {
        InitializeComponent();
        InitialiseToolInput();
        InitialiseGizmos();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        isAttached = true;
        QueueRender();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        isAttached = false;
        session?.Dispose();
        session = null;
        RendererFrameImage.Source = null;
        bitmapWriter.Dispose();
        base.OnDetachedFromVisualTree(e);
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

    // several edits in one dispatcher pass, like a drag or an undo, collapse into one render
    private void QueueRender()
    {
        UpdateGizmos();
        if (renderQueued)
        {
            return;
        }

        renderQueued = true;
        Dispatcher.UIThread.Post(RenderNow, DispatcherPriority.Background);
    }

    private void RenderNow()
    {
        renderQueued = false;
        if (!isAttached || viewModel is null || rendererFailed)
        {
            return;
        }

        // headless sessions have no desktop lifetime and may have no gpu, so skip the live renderer
        bool hasDesktopLifetime = Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime;
        if (!hasDesktopLifetime)
        {
            RendererFrameImage.IsVisible = false;
            return;
        }

        PixelSize renderSize = CurrentRenderSize();
        if (renderSize.Width <= 0 || renderSize.Height <= 0)
        {
            return;
        }

        try
        {
            session ??= new ViewportRenderSession(renderSize.Width, renderSize.Height);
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
                    viewModel.ShowOverlays);
            }
            bitmapWriter.Present(frame.Frame, RendererFrameImage);
            ShowFrameStats(frame);
        }
        catch (RendererUnavailableException exception)
        {
            ShowRendererFailure(exception);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            // scene or asset problems such as a parent cycle or a broken mesh; the next edit tries again
            ShowStatus("Scene could not be drawn: " + exception.Message);
        }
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

    private void ShowFrameStats(ViewportFrame frame)
    {
        double milliseconds = frame.RenderMilliseconds;
        double framesPerSecond = MillisecondsPerSecond / Math.Max(milliseconds, 0.001);
        FrameTimeText.Text = milliseconds.ToString("0.0", CultureInfo.InvariantCulture) + " ms";
        FramesPerSecondText.Text = framesPerSecond.ToString("0", CultureInfo.InvariantCulture) + " FPS";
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
