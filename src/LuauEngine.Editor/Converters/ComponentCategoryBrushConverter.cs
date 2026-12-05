using System.Globalization;
using Avalonia.Data.Converters;

namespace LuauEngine.Editor.Converters;

public sealed class ComponentCategoryBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string category = value as string ?? string.Empty;
        return category switch
        {
            "Rendering" or "Object" => KindPalette.MeshBrush,
            "Scripting" => KindPalette.ScriptBrush,
            "Physics" or "Physics 2D" => KindPalette.PhysicsBrush,
            "Audio" => KindPalette.AudioBrush,
            "Network" => KindPalette.NetworkBrush,
            "UI" => KindPalette.GuiElementBrush,
            _ => KindPalette.CoreBrush
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
