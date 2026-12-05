using LuauEngine.Rendering;
using LuauEngine.Runtime;
using LuauEngine.Scene;
using LuauEngine.Scripting;
using NumericsVector2 = System.Numerics.Vector2;

namespace LuauEngine.Gameplay;

public sealed partial class ScriptGameSystem
{
    private void RegisterScreenGuiApi()
    {
        runtime.Register("ui", "set_text", call =>
        {
            if (!TryGetGuiElement(call, "ui.set_text", 1, out GuiElementComponent? element, out int error))
            {
                return error;
            }

            element!.Text = call.GetString(2);
            return 0;
        });

        runtime.Register("ui", "get_text", call =>
        {
            if (!TryGetEntityArgument(call, "ui.get_text", 1, out Entity entity, out int error))
            {
                return error;
            }

            GameContext current = RequireContext();
            if (!current.World.TryGetComponent(entity, out GuiElementComponent? element))
            {
                return call.ReturnNil();
            }

            return call.Return(element.Text);
        });

        runtime.Register("ui", "set_visible", call =>
        {
            if (!TryGetEntityArgument(call, "ui.set_visible", 1, out Entity entity, out int error))
            {
                return error;
            }

            bool visible = call.GetBoolean(2);
            GameContext current = RequireContext();
            bool updated = false;
            if (current.World.TryGetComponent(entity, out GuiElementComponent? element))
            {
                element.Visible = visible;
                updated = true;
            }

            if (current.World.TryGetComponent(entity, out ScreenGuiComponent? screenGui))
            {
                screenGui.Enabled = visible;
                updated = true;
            }

            if (!updated)
            {
                return call.Error("ui.set_visible: entity " + entity.Id + " has no ScreenGui or GuiElement component.");
            }

            return 0;
        });

        runtime.Register("ui", "is_visible", call =>
        {
            if (!TryGetEntityArgument(call, "ui.is_visible", 1, out Entity entity, out int error))
            {
                return error;
            }

            GameContext current = RequireContext();
            if (current.World.TryGetComponent(entity, out GuiElementComponent? element))
            {
                return call.Return(element.Visible);
            }

            if (current.World.TryGetComponent(entity, out ScreenGuiComponent? screenGui))
            {
                return call.Return(screenGui.Enabled);
            }

            return call.Return(false);
        });

        runtime.Register("ui", "set_progress", call =>
        {
            if (!TryGetGuiElement(call, "ui.set_progress", 1, out GuiElementComponent? element, out int error))
            {
                return error;
            }

            double value = call.GetNumber(2);
            if (!double.IsFinite(value))
            {
                return call.Error("ui.set_progress: argument 2 must be a finite number.");
            }

            element!.Progress = Math.Clamp(value, 0.0, 1.0);
            return 0;
        });

        runtime.Register("ui", "set_bg_color", call =>
        {
            if (!TryGetGuiElement(call, "ui.set_bg_color", 1, out GuiElementComponent? element, out int error))
            {
                return error;
            }

            string hex = call.GetString(2);
            if (!TryParseHexColor(hex, out _))
            {
                return call.Error("ui.set_bg_color: argument 2 must be a '#RRGGBB' color, got '" + hex + "'.");
            }

            element!.BackgroundColor = hex;
            if (call.ArgCount >= 3 && call.GetType(3) != LuauType.Nil)
            {
                double opacity = call.GetNumber(3);
                if (!double.IsFinite(opacity))
                {
                    return call.Error("ui.set_bg_color: argument 3 must be a finite number.");
                }

                element.BackgroundOpacity = Math.Clamp(opacity, 0.0, 1.0);
            }

            return 0;
        });

        runtime.Register("ui", "is_hovered", call =>
        {
            if (!TryGetEntityArgument(call, "ui.is_hovered", 1, out Entity entity, out int error))
            {
                return error;
            }

            return call.Return(IsGuiEntityHovered(entity));
        });

        runtime.Register("ui", "is_clicked", call =>
        {
            if (!TryGetEntityArgument(call, "ui.is_clicked", 1, out Entity entity, out int error))
            {
                return error;
            }

            InputState input = RequireContext().Input;
            bool pressed = phase == ScriptPhase.FixedUpdate
                ? input.WasPressedSinceLastFixedStep(MouseButton.Left)
                : input.WasPressed(MouseButton.Left);
            return call.Return(pressed && IsGuiEntityHovered(entity));
        });
    }

    private bool TryGetGuiElement(
        LuauCall call,
        string functionName,
        int argIndex,
        out GuiElementComponent? element,
        out int error)
    {
        element = null;
        if (!TryGetEntityArgument(call, functionName, argIndex, out Entity entity, out error))
        {
            return false;
        }

        GameContext current = RequireContext();
        if (!current.World.TryGetComponent(entity, out element))
        {
            error = call.Error(functionName + ": entity " + entity.Id + " has no GuiElement component.");
            return false;
        }

        return true;
    }

    private bool IsGuiEntityHovered(Entity entity)
    {
        GameContext current = RequireContext();
        NumericsVector2 screenSize = current.Input.ScreenSize;
        int width = screenSize.X > 0f
            ? (int)MathF.Round(screenSize.X)
            : (int)ScreenGuiComponent.DefaultReferenceWidth;
        int height = screenSize.Y > 0f
            ? (int)MathF.Round(screenSize.Y)
            : (int)ScreenGuiComponent.DefaultReferenceHeight;
        IReadOnlyList<ResolvedGuiElement> resolved = ScreenGuiLayout.Resolve(current.World, width, height);
        NumericsVector2 mouse = current.Input.MousePosition;

        foreach (ResolvedGuiElement item in resolved)
        {
            if (item.Entity == entity)
            {
                return item.Bounds.Contains(mouse.X, mouse.Y);
            }
        }

        return false;
    }
}
