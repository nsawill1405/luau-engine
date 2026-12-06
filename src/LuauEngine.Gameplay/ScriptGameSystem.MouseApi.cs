using LuauEngine.Runtime;
using LuauEngine.Scripting;
using NumericsVector2 = System.Numerics.Vector2;

namespace LuauEngine.Gameplay;

// mouse and screen functions in the input table. positions are viewport pixels with the origin top-left
public sealed partial class ScriptGameSystem
{
    private void RegisterMouseApi()
    {
        runtime.Register("input", "mouse_position", call =>
        {
            NumericsVector2 position = RequireContext().Input.MousePosition;
            return ReturnPair(call, position);
        });

        runtime.Register("input", "mouse_delta", call =>
        {
            NumericsVector2 delta = RequireContext().Input.MouseDelta;
            return ReturnPair(call, delta);
        });

        runtime.Register("input", "mouse_down", call =>
        {
            if (!TryGetMouseButton(call, "input.mouse_down", out MouseButton button, out int error))
            {
                return error;
            }

            return call.Return(RequireContext().Input.IsDown(button));
        });

        runtime.Register("input", "mouse_pressed", call =>
        {
            if (!TryGetMouseButton(call, "input.mouse_pressed", out MouseButton button, out int error))
            {
                return error;
            }

            InputState input = RequireContext().Input;
            bool pressed = phase == ScriptPhase.FixedUpdate
                ? input.WasPressedSinceLastFixedStep(button)
                : input.WasPressed(button);
            return call.Return(pressed);
        });

        runtime.Register("input", "mouse_released", call =>
        {
            if (!TryGetMouseButton(call, "input.mouse_released", out MouseButton button, out int error))
            {
                return error;
            }

            InputState input = RequireContext().Input;
            bool released = phase == ScriptPhase.FixedUpdate
                ? input.WasReleasedSinceLastFixedStep(button)
                : input.WasReleased(button);
            return call.Return(released);
        });

        runtime.Register("input", "wheel", call => call.Return(RequireContext().Input.WheelDelta));

        runtime.Register("input", "screen_size", call =>
        {
            NumericsVector2 size = RequireContext().Input.ScreenSize;
            return ReturnPair(call, size);
        });
    }

    private static int ReturnPair(LuauCall call, NumericsVector2 value)
    {
        call.PushNumber(value.X);
        call.PushNumber(value.Y);
        return 2;
    }

    // button names are lowercase and exact, matching the rest of the script api
    private static bool TryGetMouseButton(LuauCall call, string functionName, out MouseButton button, out int error)
    {
        string buttonName = call.GetString(1);
        switch (buttonName)
        {
            case "left":
                button = MouseButton.Left;
                break;
            case "right":
                button = MouseButton.Right;
                break;
            case "middle":
                button = MouseButton.Middle;
                break;
            default:
                button = default;
                error = call.Error(
                    functionName + ": argument 1 is not a known mouse button ('" + buttonName +
                    "'); use left, right or middle.");
                return false;
        }

        error = 0;
        return true;
    }
}
