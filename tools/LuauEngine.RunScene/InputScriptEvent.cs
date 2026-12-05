using System.Numerics;
using LuauEngine.Runtime;

namespace LuauEngine.RunScene;

// Frame is zero-based; the event is applied just before that frame's Tick
public abstract record InputScriptEvent(int Frame)
{
    public abstract string Description { get; }

    public abstract void Apply(InputState input);
}

public sealed record KeyInputEvent(int Frame, Key Key, bool Down) : InputScriptEvent(Frame)
{
    public override string Description => Key.ToString();

    public override void Apply(InputState input)
    {
        if (Down)
        {
            input.KeyDown(Key);
        }
        else
        {
            input.KeyUp(Key);
        }
    }
}

public sealed record MouseButtonInputEvent(int Frame, MouseButton Button, bool Down) : InputScriptEvent(Frame)
{
    public override string Description => "mouse " + Button.ToString().ToLowerInvariant();

    public override void Apply(InputState input)
    {
        if (Down)
        {
            input.MouseButtonDown(Button);
        }
        else
        {
            input.MouseButtonUp(Button);
        }
    }
}

// positions are pixels in the render size, origin top-left
public sealed record MouseMoveInputEvent(int Frame, Vector2 Position) : InputScriptEvent(Frame)
{
    public override string Description => "mouse move";

    public override void Apply(InputState input)
    {
        input.MouseMove(Position);
    }
}

public sealed record WheelInputEvent(int Frame, double Delta) : InputScriptEvent(Frame)
{
    public override string Description => "wheel";

    public override void Apply(InputState input)
    {
        input.MouseWheel(Delta);
    }
}
