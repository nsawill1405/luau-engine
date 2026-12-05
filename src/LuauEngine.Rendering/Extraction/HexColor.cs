using System.Globalization;
using System.Numerics;

namespace LuauEngine.Rendering;

internal static class HexColor
{
    private const float ChannelMaximum = 255f;

    // parses #RRGGBB into 0..1 channels
    public static bool TryParse(string? text, out Vector3 color)
    {
        color = Vector3.Zero;
        if (text is null || text.Length != 7 || text[0] != '#')
        {
            return false;
        }

        bool redParsed = TryParseChannel(text, 1, out int red);
        bool greenParsed = TryParseChannel(text, 3, out int green);
        bool blueParsed = TryParseChannel(text, 5, out int blue);
        if (!redParsed || !greenParsed || !blueParsed)
        {
            return false;
        }

        color = new Vector3(red / ChannelMaximum, green / ChannelMaximum, blue / ChannelMaximum);
        return true;
    }

    private static bool TryParseChannel(string text, int start, out int value)
    {
        ReadOnlySpan<char> digits = text.AsSpan(start, 2);
        return int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
    }
}
