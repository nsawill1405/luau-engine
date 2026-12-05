using System.Globalization;
using Avalonia.Data.Converters;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Converters;

public sealed class SceneComponentBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not SceneComponent component)
        {
            return KindPalette.CoreBrush;
        }

        return component.Name switch
        {
            "Transform" => KindPalette.CoreBrush,
            "Camera" => KindPalette.CameraBrush,
            "Light" => KindPalette.LightBrush,
            "Mesh" => KindPalette.MeshBrush,
            "Sprite" => KindPalette.SpriteBrush,
            "Script" => KindPalette.ScriptBrush,
            "Luau Script" => KindPalette.ScriptBrush,
            _ => KindPalette.CoreBrush
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
