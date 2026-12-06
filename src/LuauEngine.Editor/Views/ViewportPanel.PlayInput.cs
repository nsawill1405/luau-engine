using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using LuauEngine.Editor.Input;
using NumericsVector2 = System.Numerics.Vector2;

namespace LuauEngine.Editor.Views;

// while playing, pointer events go to the play session's input instead of the editor camera.
// positions are viewport pixels (render scaling applied) with the origin top-left, matching the render size
public partial class ViewportPanel
{
    private bool IsForwardingPlayInput => viewModel is not null && viewModel.IsPlaying;

    private bool TryForwardPlayPointerPressed(PointerPressedEventArgs e)
    {
        if (!IsForwardingPlayInput)
        {
            return false;
        }

        PointerPoint point = e.GetCurrentPoint(this);
        viewModel!.PlayMouseMove(ToPlayPixels(point.Position));
        ForwardPlayButton(point.Properties.PointerUpdateKind);

        // capture so the release still arrives when it happens outside the viewport
        e.Pointer.Capture(this);
        e.Handled = true;
        return true;
    }

    private bool TryForwardPlayPointerMoved(PointerEventArgs e)
    {
        if (!IsForwardingPlayInput)
        {
            return false;
        }

        Point position = e.GetPosition(this);
        viewModel!.PlayMouseMove(ToPlayPixels(position));
        e.Handled = true;
        return true;
    }

    private bool TryForwardPlayPointerReleased(PointerReleasedEventArgs e)
    {
        if (!IsForwardingPlayInput)
        {
            return false;
        }

        PointerPoint point = e.GetCurrentPoint(this);
        viewModel!.PlayMouseMove(ToPlayPixels(point.Position));
        ForwardPlayButton(point.Properties.PointerUpdateKind);

        PointerPointProperties properties = point.Properties;
        bool anyButtonDown = properties.IsLeftButtonPressed
            || properties.IsRightButtonPressed
            || properties.IsMiddleButtonPressed
            || properties.IsXButton1Pressed
            || properties.IsXButton2Pressed;
        if (!anyButtonDown)
        {
            e.Pointer.Capture(null);
        }

        e.Handled = true;
        return true;
    }

    private bool TryForwardPlayWheel(PointerWheelEventArgs e)
    {
        if (!IsForwardingPlayInput)
        {
            return false;
        }

        viewModel!.PlayMouseWheel(e.Delta.Y, e.Delta.X);
        e.Handled = true;
        return true;
    }

    private void ForwardPlayButton(PointerUpdateKind kind)
    {
        PointerButtonChange? change = AvaloniaInputMapper.MapPointerUpdate(kind);
        if (change is null)
        {
            return;
        }

        PointerButtonChange buttonChange = change.Value;
        viewModel!.PlayMouseButton(buttonChange.Button, buttonChange.IsDown);
    }

    private void ReportPlayViewportSize()
    {
        if (viewModel is null)
        {
            return;
        }

        double scaling = RenderScaling();
        float width = (float)(Bounds.Width * scaling);
        float height = (float)(Bounds.Height * scaling);
        viewModel.SetPlayViewportSize(new NumericsVector2(width, height));
    }

    private NumericsVector2 ToPlayPixels(Point position)
    {
        double scaling = RenderScaling();
        float x = (float)(position.X * scaling);
        float y = (float)(position.Y * scaling);
        return new NumericsVector2(x, y);
    }

    private double RenderScaling()
    {
        return TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0;
    }
}
