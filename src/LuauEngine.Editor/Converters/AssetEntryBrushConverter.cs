using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Converters;

public sealed class AssetEntryBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush FolderBrush = new(Color.Parse("#F5B749"));
    private static readonly SolidColorBrush MaterialBrush = new(Color.Parse("#A78BFA"));
    private static readonly SolidColorBrush ShaderBrush = new(Color.Parse("#38BDF8"));
    private static readonly SolidColorBrush FileBrush = new(Color.Parse("#94A3B8"));
    private static readonly SolidColorBrush PrefabBrush = new(Color.Parse("#22D3EE"));

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not AssetEntryKind kind)
        {
            return FileBrush;
        }

        return kind switch
        {
            AssetEntryKind.Folder => FolderBrush,
            AssetEntryKind.Script => KindPalette.ScriptBrush,
            AssetEntryKind.Scene => KindPalette.SceneBrush,
            AssetEntryKind.Texture => KindPalette.SpriteBrush,
            AssetEntryKind.Mesh => KindPalette.MeshBrush,
            AssetEntryKind.Audio => KindPalette.AudioBrush,
            AssetEntryKind.Material => MaterialBrush,
            AssetEntryKind.Shader => ShaderBrush,
            AssetEntryKind.PostEffect => KindPalette.PostBrush,
            AssetEntryKind.Prefab => PrefabBrush,
            AssetEntryKind.InputMap => KindPalette.ScriptBrush,
            AssetEntryKind.Tileset => KindPalette.TilemapBrush,
            AssetEntryKind.SpriteAnimation => KindPalette.AnimationBrush,
            _ => FileBrush
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
