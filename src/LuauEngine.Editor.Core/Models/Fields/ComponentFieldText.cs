using System.Globalization;
using LuauEngine.Assets;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.Models;

// turns field values into inspector text and back; parsing checks the field's own range,
// while cross-field rules such as far clip beyond near clip are left to SceneValidator
public static class ComponentFieldText
{
    private const int HexColorLength = 7;

    public static string Format(ComponentFieldKind kind, object value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return kind switch
        {
            ComponentFieldKind.Number => ((double)value).ToString(CultureInfo.InvariantCulture),
            ComponentFieldKind.Integer => ((long)value).ToString(CultureInfo.InvariantCulture),
            ComponentFieldKind.Text => (string)value,
            ComponentFieldKind.Color => (string)value,
            ComponentFieldKind.AssetReference => (string)value,
            ComponentFieldKind.Layer => ((int)value).ToString(CultureInfo.InvariantCulture),
            ComponentFieldKind.LayerMask => FormatLayerMask((uint)value),
            _ => string.Empty
        };
    }

    // "Everything", "Nothing", or the included layer numbers such as "0, 1, 4"
    public static string FormatLayerMask(uint mask)
    {
        if (mask == uint.MaxValue)
        {
            return "Everything";
        }

        if (mask == 0)
        {
            return "Nothing";
        }

        List<string> layers = new();
        for (int layer = 0; layer <= ColliderComponent.MaximumLayer; layer += 1)
        {
            uint bit = 1u << layer;
            if ((mask & bit) != 0)
            {
                layers.Add(layer.ToString(CultureInfo.InvariantCulture));
            }
        }

        return string.Join(", ", layers);
    }

    public static string FormatAxis(object value, int axis)
    {
        double? axisValue = value switch
        {
            Vector2 vector2 when axis == 0 => vector2.X,
            Vector2 vector2 when axis == 1 => vector2.Y,
            Vector3 vector3 when axis == 0 => vector3.X,
            Vector3 vector3 when axis == 1 => vector3.Y,
            Vector3 vector3 when axis == 2 => vector3.Z,
            _ => null
        };

        if (axisValue is null)
        {
            return string.Empty;
        }

        return axisValue.Value.ToString(CultureInfo.InvariantCulture);
    }

    public static Vector2 WithAxis(Vector2 vector, int axis, double value)
    {
        return axis switch
        {
            0 => vector with { X = value },
            1 => vector with { Y = value },
            _ => throw new ArgumentOutOfRangeException(nameof(axis), "A 2D vector has only X and Y.")
        };
    }

    public static Vector3 WithAxis(Vector3 vector, int axis, double value)
    {
        return axis switch
        {
            0 => vector with { X = value },
            1 => vector with { Y = value },
            2 => vector with { Z = value },
            _ => throw new ArgumentOutOfRangeException(nameof(axis), "A 3D vector has only X, Y and Z.")
        };
    }

    public static bool TryParse(ComponentField field, string text, out object? value, out string reason)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(text);

        switch (field.Kind)
        {
            case ComponentFieldKind.Number:
                return TryParseNumber(field, text, out value, out reason);
            case ComponentFieldKind.Integer:
                return TryParseInteger(field, text, out value, out reason);
            case ComponentFieldKind.Text:
                value = text;
                reason = string.Empty;
                return true;
            case ComponentFieldKind.Color:
                return TryParseColor(text, out value, out reason);
            case ComponentFieldKind.AssetReference:
                return TryParseAssetId(text, out value, out reason);
            default:
                value = null;
                reason = "it cannot be edited as text";
                return false;
        }
    }

    public static bool TryParseFiniteNumber(string text, out double value, out string reason)
    {
        bool parsed = double.TryParse(
            text.Trim(),
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out value);
        if (!parsed)
        {
            reason = "'" + text + "' is not a number";
            return false;
        }

        if (!double.IsFinite(value))
        {
            reason = "it must be a finite number";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    public static bool IsHexColor(string text)
    {
        if (text.Length != HexColorLength || text[0] != '#')
        {
            return false;
        }

        ReadOnlySpan<char> digits = text.AsSpan(1);
        return int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _);
    }

    private static bool TryParseNumber(ComponentField field, string text, out object? value, out string reason)
    {
        value = null;
        if (!TryParseFiniteNumber(text, out double number, out reason))
        {
            return false;
        }

        if (!IsInRange(field, number, out reason))
        {
            return false;
        }

        value = number;
        return true;
    }

    private static bool TryParseInteger(ComponentField field, string text, out object? value, out string reason)
    {
        value = null;
        bool parsed = long.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long number);
        if (!parsed)
        {
            reason = "'" + text + "' is not a whole number";
            return false;
        }

        if (!IsInRange(field, number, out reason))
        {
            return false;
        }

        value = number;
        return true;
    }

    private static bool IsInRange(ComponentField field, double number, out string reason)
    {
        if (field.Minimum is double minimum && number < minimum)
        {
            reason = "it must be at least " + minimum.ToString(CultureInfo.InvariantCulture);
            return false;
        }

        if (field.Maximum is double maximum && number > maximum)
        {
            reason = "it must be at most " + maximum.ToString(CultureInfo.InvariantCulture);
            return false;
        }

        reason = string.Empty;
        return true;
    }

    private static bool TryParseColor(string text, out object? value, out string reason)
    {
        string trimmed = text.Trim();
        string withHash = trimmed.StartsWith('#') ? trimmed : "#" + trimmed;
        string normalized = withHash.ToUpperInvariant();
        if (!IsHexColor(normalized))
        {
            value = null;
            reason = "'" + text + "' is not a #RRGGBB color";
            return false;
        }

        value = normalized;
        reason = string.Empty;
        return true;
    }

    // an empty id means no asset; anything else must be a real asset id
    private static bool TryParseAssetId(string text, out object? value, out string reason)
    {
        string trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            value = string.Empty;
            reason = string.Empty;
            return true;
        }

        try
        {
            AssetId assetId = AssetId.Parse(trimmed);
            value = assetId.ToString();
            reason = string.Empty;
            return true;
        }
        catch (FormatException)
        {
            value = null;
            reason = "'" + text + "' is not an asset id";
            return false;
        }
    }
}
