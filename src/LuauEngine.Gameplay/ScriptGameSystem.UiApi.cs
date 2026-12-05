using LuauEngine.Rendering;
using LuauEngine.Scripting;

namespace LuauEngine.Gameplay;

public sealed partial class ScriptGameSystem
{
    private Vector4Color uiColor = Vector4Color.White;

    public HudFrame Hud { get; } = new();

    private void RegisterUiApi()
    {
        runtime.Register("ui", "color", call =>
        {
            if (!TryRequireUpdatePhase(call, "ui.color", out int error))
            {
                return error;
            }

            float red = GetFiniteNumber(call, "ui.color", 1, out error);
            if (error != 0)
            {
                return error;
            }

            float green = GetFiniteNumber(call, "ui.color", 2, out error);
            if (error != 0)
            {
                return error;
            }

            float blue = GetFiniteNumber(call, "ui.color", 3, out error);
            if (error != 0)
            {
                return error;
            }

            double alphaNumber = call.GetNumberOr(4, 1.0);
            if (!double.IsFinite(alphaNumber))
            {
                return call.Error("ui.color: argument 4 must be a finite number.");
            }

            uiColor = new Vector4Color(red, green, blue, (float)alphaNumber);
            return 0;
        });

        runtime.Register("ui", "text", call =>
        {
            if (!TryRequireUpdatePhase(call, "ui.text", out int error))
            {
                return error;
            }

            string text = call.GetString(1);
            float x = GetFiniteNumber(call, "ui.text", 2, out error);
            if (error != 0)
            {
                return error;
            }

            float y = GetFiniteNumber(call, "ui.text", 3, out error);
            if (error != 0)
            {
                return error;
            }

            double sizeNumber = call.GetNumberOr(4, 32.0);
            if (!double.IsFinite(sizeNumber) || sizeNumber <= 0)
            {
                return call.Error("ui.text: argument 4 must be a positive finite number.");
            }

            string anchorName = call.GetStringOr(5, "top_left");
            if (!TryParseAnchor(anchorName, out HudAnchor anchor))
            {
                return call.Error("ui.text: argument 5 has unknown anchor '" + anchorName + "'.");
            }

            Hud.AddText(new HudText(text, x, y, (float)sizeNumber, uiColor, anchor));
            return 0;
        });

        runtime.Register("ui", "rect", call =>
        {
            if (!TryRequireUpdatePhase(call, "ui.rect", out int error))
            {
                return error;
            }

            float x = GetFiniteNumber(call, "ui.rect", 1, out error);
            if (error != 0)
            {
                return error;
            }

            float y = GetFiniteNumber(call, "ui.rect", 2, out error);
            if (error != 0)
            {
                return error;
            }

            float width = GetFiniteNumber(call, "ui.rect", 3, out error);
            if (error != 0)
            {
                return error;
            }

            float height = GetFiniteNumber(call, "ui.rect", 4, out error);
            if (error != 0)
            {
                return error;
            }

            string anchorName = call.GetStringOr(5, "top_left");
            if (!TryParseAnchor(anchorName, out HudAnchor anchor))
            {
                return call.Error("ui.rect: argument 5 has unknown anchor '" + anchorName + "'.");
            }

            Hud.AddRect(new HudRect(x, y, width, height, uiColor, anchor));
            return 0;
        });

        RegisterScreenGuiApi();
    }

    // ui calls only make sense while update() runs; anywhere else there is no frame being drawn
    private bool TryRequireUpdatePhase(LuauCall call, string function, out int error)
    {
        if (phase == ScriptPhase.Update)
        {
            error = 0;
            return true;
        }

        error = call.Error(function + ": ui calls are only valid inside update().");
        return false;
    }

    private static float GetFiniteNumber(LuauCall call, string function, int index, out int error)
    {
        double value = call.GetNumber(index);
        if (!double.IsFinite(value))
        {
            error = call.Error(function + ": argument " + index + " must be a finite number.");
            return 0f;
        }

        error = 0;
        return (float)value;
    }

    private static bool TryParseAnchor(string name, out HudAnchor anchor)
    {
        anchor = name switch
        {
            "top_left" => HudAnchor.TopLeft,
            "top" => HudAnchor.Top,
            "top_right" => HudAnchor.TopRight,
            "left" => HudAnchor.Left,
            "center" => HudAnchor.Center,
            "right" => HudAnchor.Right,
            "bottom_left" => HudAnchor.BottomLeft,
            "bottom" => HudAnchor.Bottom,
            "bottom_right" => HudAnchor.BottomRight,
            _ => (HudAnchor)(-1),
        };
        return anchor != (HudAnchor)(-1);
    }
}
