using LuauEngine.Rendering;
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

        runtime.Register("input", "mouse_normalized_position", call =>
        {
            InputState input = RequireContext().Input;
            if (input.ScreenSize.X <= 0f || input.ScreenSize.Y <= 0f)
            {
                return ReturnPair(call, NumericsVector2.Zero);
            }

            return ReturnPair(
                call,
                new NumericsVector2(
                    input.MousePosition.X / input.ScreenSize.X,
                    input.MousePosition.Y / input.ScreenSize.Y));
        });

        runtime.Register("input", "mouse_in_viewport", call =>
        {
            InputState input = RequireContext().Input;
            bool inside = input.ScreenSize.X > 0f &&
                input.ScreenSize.Y > 0f &&
                input.MousePosition.X >= 0f &&
                input.MousePosition.Y >= 0f &&
                input.MousePosition.X <= input.ScreenSize.X &&
                input.MousePosition.Y <= input.ScreenSize.Y;
            return call.Return(inside);
        });

        runtime.Register("input", "mouse_ray", call =>
        {
            InputState input = RequireContext().Input;
            if (input.ScreenSize.X <= 0f || input.ScreenSize.Y <= 0f)
            {
                return call.Error("input.mouse_ray: the viewport size is not known yet.");
            }

            float aspectRatio = input.ScreenSize.X / input.ScreenSize.Y;
            RenderCamera camera = SceneRenderExtractor.ExtractWorldCamera(RequireContext().World, aspectRatio);
            (System.Numerics.Vector3 origin, System.Numerics.Vector3 direction) = camera.ScreenPointToRay(
                input.MousePosition.X,
                input.MousePosition.Y,
                input.ScreenSize.X,
                input.ScreenSize.Y);
            call.PushVector(origin);
            call.PushVector(direction);
            return 2;
        });

        runtime.Register("input", "wheel", call => call.Return(RequireContext().Input.WheelDelta));

        runtime.Register("input", "wheel_y", call => call.Return(RequireContext().Input.WheelDelta));

        runtime.Register("input", "wheel_x", call => call.Return(RequireContext().Input.WheelDeltaX));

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
            case "back":
                button = MouseButton.Back;
                break;
            case "forward":
                button = MouseButton.Forward;
                break;
            default:
                button = default;
                error = call.Error(
                    functionName + ": argument 1 is not a known mouse button ('" + buttonName +
                    "'); use left, right, middle, back or forward.");
                return false;
        }

        error = 0;
        return true;
    }
}
