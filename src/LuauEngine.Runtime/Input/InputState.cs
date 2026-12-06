using System.Numerics;

namespace LuauEngine.Runtime;

// the host feeds platform events in; games read held state and edges.
// frame edges (WasPressed, WasReleased, mouse delta, wheel) last until EndFrame.
// fixed-step edges (WasPressedSinceLastFixedStep...) last until EndFixedStep, which the game loop calls after
// every fixed step, so a tap that lands in a frame with no fixed step is still seen by the next one.
public sealed class InputState
{
    private readonly ButtonEdges<Key> _keys = new();
    private readonly ButtonEdges<MouseButton> _mouseButtons = new();
    private bool _hasMousePosition;
    private bool _isInFrame;

    public Vector2 MousePosition { get; private set; }

    public Vector2 MouseDelta { get; private set; }

    public double WheelDelta { get; private set; }

    public double WheelDeltaX { get; private set; }

    // size of the surface mouse positions are measured in, in pixels; zero until the host reports it
    public Vector2 ScreenSize { get; private set; }

    public void KeyDown(Key key)
    {
        RequireDefined(key);
        if (key == Key.Unknown)
        {
            return;
        }

        _keys.Press(key);
    }

    public void KeyUp(Key key)
    {
        RequireDefined(key);
        if (key == Key.Unknown)
        {
            return;
        }

        _keys.Release(key);
    }

    public void MouseButtonDown(MouseButton button)
    {
        RequireDefined(button);
        _mouseButtons.Press(button);
    }

    public void MouseButtonUp(MouseButton button)
    {
        RequireDefined(button);
        _mouseButtons.Release(button);
    }

    // the first move only sets the position; there is nothing to measure a delta from yet
    public void MouseMove(Vector2 position)
    {
        bool isFinite = float.IsFinite(position.X) && float.IsFinite(position.Y);
        if (!isFinite)
        {
            throw new ArgumentOutOfRangeException(nameof(position), "Mouse position must be finite.");
        }

        if (_hasMousePosition)
        {
            Vector2 movement = position - MousePosition;
            MouseDelta += movement;
        }

        MousePosition = position;
        _hasMousePosition = true;
    }

    public void SetScreenSize(Vector2 size)
    {
        bool isValid = float.IsFinite(size.X) && float.IsFinite(size.Y) && size.X >= 0f && size.Y >= 0f;
        if (!isValid)
        {
            throw new ArgumentOutOfRangeException(nameof(size), "Screen size must be finite and not negative.");
        }

        ScreenSize = size;
    }

    public void MouseWheel(double delta)
    {
        MouseWheel2D(0.0, delta);
    }

    public void MouseWheel2D(double deltaX, double deltaY)
    {
        if (!double.IsFinite(deltaX) || !double.IsFinite(deltaY))
        {
            throw new ArgumentOutOfRangeException(nameof(deltaX), "Wheel deltas must be finite.");
        }

        WheelDeltaX += deltaX;
        WheelDelta += deltaY;
    }

    // focus loss: everything held is released, which reports WasReleased like a normal key up
    public void ReleaseAll()
    {
        _keys.ReleaseAll();
        _mouseButtons.ReleaseAll();
    }

    // pointer capture loss: only the mouse buttons are released, held keys stay down
    public void ReleaseMouseButtons()
    {
        _mouseButtons.ReleaseAll();
    }

    public bool IsDown(Key key)
    {
        return _keys.IsDown(key);
    }

    public bool WasPressed(Key key)
    {
        return _keys.WasPressed(key);
    }

    public bool WasReleased(Key key)
    {
        return _keys.WasReleased(key);
    }

    public bool WasPressedSinceLastFixedStep(Key key)
    {
        return _keys.WasPressedSinceLastFixedStep(key);
    }

    public bool WasReleasedSinceLastFixedStep(Key key)
    {
        return _keys.WasReleasedSinceLastFixedStep(key);
    }

    public bool IsDown(MouseButton button)
    {
        return _mouseButtons.IsDown(button);
    }

    public bool WasPressed(MouseButton button)
    {
        return _mouseButtons.WasPressed(button);
    }

    public bool WasReleased(MouseButton button)
    {
        return _mouseButtons.WasReleased(button);
    }

    public bool WasPressedSinceLastFixedStep(MouseButton button)
    {
        return _mouseButtons.WasPressedSinceLastFixedStep(button);
    }

    public bool WasReleasedSinceLastFixedStep(MouseButton button)
    {
        return _mouseButtons.WasReleasedSinceLastFixedStep(button);
    }

    public void BeginFrame()
    {
        if (_isInFrame)
        {
            throw new InvalidOperationException("BeginFrame was called twice without EndFrame.");
        }

        _isInFrame = true;
    }

    public void EndFixedStep()
    {
        _keys.ClearFixedStepEdges();
        _mouseButtons.ClearFixedStepEdges();
    }

    public void EndFrame()
    {
        if (!_isInFrame)
        {
            throw new InvalidOperationException("EndFrame was called without BeginFrame.");
        }

        _keys.ClearFrameEdges();
        _mouseButtons.ClearFrameEdges();
        MouseDelta = Vector2.Zero;
        WheelDelta = 0.0;
        WheelDeltaX = 0.0;
        _isInFrame = false;
    }

    private static void RequireDefined<TValue>(TValue value)
        where TValue : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown " + typeof(TValue).Name + " value.");
        }
    }
}
