using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using LuauEngine.Rendering;
using LuauEngine.Runtime;
using LuauEngine.Scripting;

namespace LuauEngine.Editor.Views;

public partial class ViewportPanel : UserControl
{
    private const int RenderWidth = 320;
    private const int RenderHeight = 180;
    private const string ProbeScriptId = "viewport_probe";
    private const string ProbeScript = """
phase = (phase or 0) + (dt or 0) * 0.18
phase = phase % 1
return 0.5 - (math.cos(phase * math.pi * 2) * 0.5)
""";

    private readonly FixedTimestepLoop _timestepLoop = new(1.0 / 60.0);
    private readonly Stopwatch _frameStopwatch = new();
    private VeldridOffscreenRenderer? _renderer;
    private LuauVirtualMachine? _luau;
    private double _intensity;
    private byte[]? _bgraPixels;
    private DispatcherTimer? _timer;
    private bool _rendererFailed;
    private bool _scriptFailed;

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
        _luau?.Dispose();
        _luau = null;
        _bgraPixels = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void StartRenderer()
    {
        if (_renderer != null || _rendererFailed)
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

        try
        {
            _renderer = new VeldridOffscreenRenderer(RenderWidth, RenderHeight);
            _luau = new LuauVirtualMachine();
            var preparation = _luau.PrepareNumberScript(ProbeScriptId, ProbeScript);
            if (!preparation.Success)
            {
                throw new InvalidOperationException(preparation.Error);
            }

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
        _timestepLoop.Advance(frameSeconds, AdvanceProbeScript);
        var frame = _renderer.Render(_intensity);
        CopyFrame(frame);
    }

    private void AdvanceProbeScript(double fixedDeltaSeconds)
    {
        if (_luau == null || _scriptFailed)
        {
            return;
        }

        _luau.SetNumber("dt", fixedDeltaSeconds);
        var result = _luau.CallNumberScript(ProbeScriptId);
        if (!result.Success || result.Number == null)
        {
            _scriptFailed = true;
            return;
        }

        _intensity = result.Number.Value;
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
