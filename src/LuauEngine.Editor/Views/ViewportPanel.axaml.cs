using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using LuauEngine.Rendering;
using LuauEngine.Runtime;

namespace LuauEngine.Editor.Views;

public partial class ViewportPanel : UserControl
{
    private const int RenderWidth = 320;
    private const int RenderHeight = 180;

    private readonly FixedTimestepLoop _timestepLoop = new(1.0 / 60.0);
    private readonly ProbeSimulation _simulation = new();
    private readonly Stopwatch _frameStopwatch = new();
    private VeldridOffscreenRenderer? _renderer;
    private byte[]? _bgraPixels;
    private DispatcherTimer? _timer;
    private bool _rendererFailed;

    public ViewportPanel()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        StartRenderer();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _timer?.Stop();
        _timer = null;
        _renderer?.Dispose();
        _renderer = null;
        _bgraPixels = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void StartRenderer()
    {
        if (_renderer != null || _rendererFailed)
        {
            return;
        }

        try
        {
            _renderer = new VeldridOffscreenRenderer(RenderWidth, RenderHeight);
            _frameStopwatch.Restart();
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
            _timer.Tick += RenderTick;
            _timer.Start();
        }
        catch
        {
            _rendererFailed = true;
            RendererFrameImage.IsVisible = false;
        }
    }

    private void RenderTick(object? sender, EventArgs e)
    {
        if (_renderer == null)
        {
            return;
        }

        var frameSeconds = Math.Min(_frameStopwatch.Elapsed.TotalSeconds, 0.25);
        _frameStopwatch.Restart();
        _timestepLoop.Advance(frameSeconds, _simulation.FixedUpdate);
        var frame = _renderer.Render(_simulation.Intensity);
        CopyFrame(frame);
    }

    private void CopyFrame(RenderedFrame frame)
    {
        var requiredLength = frame.Width * frame.Height * 4;
        if (_bgraPixels == null || _bgraPixels.Length != requiredLength)
        {
            _bgraPixels = new byte[requiredLength];
        }

        var source = frame.RgbaPixels;
        var target = _bgraPixels;
        for (var index = 0; index < requiredLength; index += 4)
        {
            target[index] = source[index + 2];
            target[index + 1] = source[index + 1];
            target[index + 2] = source[index];
            target[index + 3] = byte.MaxValue;
        }

        var pinnedPixels = GCHandle.Alloc(target, GCHandleType.Pinned);
        try
        {
            RendererFrameImage.Source = new WriteableBitmap(
                PixelFormat.Bgra8888,
                AlphaFormat.Opaque,
                pinnedPixels.AddrOfPinnedObject(),
                new PixelSize(frame.Width, frame.Height),
                new Vector(96, 96),
                frame.Width * 4);
        }
        finally
        {
            pinnedPixels.Free();
        }
    }
}
