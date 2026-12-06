using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Converters;

public sealed class AssetEntryGeometryConverter : IValueConverter
{
    private static readonly Geometry FolderGeometry = Geometry.Parse(
        "M2,4.5 C2,3.7 2.7,3 3.5,3 H7.5 L9.5,5 H14.5 C15.3,5 16,5.7 16,6.5 " +
        "V13.5 C16,14.3 15.3,15 14.5,15 H3.5 C2.7,15 2,14.3 2,13.5 Z");

    private static readonly Geometry ScriptGeometry = Geometry.Parse(
        "M4,2.5 H11 L14,5.5 V15.5 H4 Z M6.5,9.5 L8.5,11.5 L6.5,13.5 M10,13.5 H12.2");

    private static readonly Geometry SceneGeometry = Geometry.Parse(
        "M9,2.2 L15,5.6 V12.4 L9,15.8 L3,12.4 V5.6 Z M3,5.6 L9,9 L15,5.6 M9,9 V15.8");

    private static readonly Geometry TextureGeometry = Geometry.Parse(
        "M2.5,3.5 H15.5 V14.5 H2.5 Z M3,13 L6.8,9 L9.8,11.8 L12.2,9.5 L15,13 M6.5,6.8 A1.1,1.1 0 1 1 6.49,6.8");

    private static readonly Geometry MeshGeometry = Geometry.Parse(
        "M9,2.5 L15,5.8 L9,9.1 L3,5.8 Z M3,5.8 V12.4 L9,15.7 V9.1 M15,5.8 V12.4 L9,15.7");

    private static readonly Geometry AudioGeometry = Geometry.Parse(
        "M3,7.2 H6 L10,4 V14 L6,10.8 H3 Z M12.5,6.5 C13.8,7.8 13.8,10.2 12.5,11.5 M14.3,4.8 C16.4,7 16.4,11 14.3,13.2");

    private static readonly Geometry MaterialGeometry = Geometry.Parse(
        "M9,2.5 A6.5,6.5 0 1 0 9,15.5 A6.5,6.5 0 1 0 9,2.5 M9,2.5 C11.6,4.6 11.6,13.4 9,15.5 M3.2,9 H14.8");

    private static readonly Geometry ShaderGeometry = Geometry.Parse(
        "M9,2 L11.2,6.8 L16,9 L11.2,11.2 L9,16 L6.8,11.2 L2,9 L6.8,6.8 Z");

    private static readonly Geometry PostEffectGeometry = Geometry.Parse(
        "M9,2.5 A6.5,6.5 0 1 0 9,15.5 A6.5,6.5 0 1 0 9,2.5 M9,6 A3,3 0 1 0 9,12 A3,3 0 1 0 9,6");

    private static readonly Geometry PrefabGeometry = Geometry.Parse(
        "M9,2.5 L15,5.8 L9,9.1 L3,5.8 Z M3,5.8 V12.4 L9,15.7 V9.1 M15,5.8 V12.4 L9,15.7 M3,5.8 L9,9.1 L15,5.8");

    private static readonly Geometry InputMapGeometry = Geometry.Parse(
        "M4.5,2.5 H13.5 V13.5 H4.5 Z M7,5.5 H11 M7,8 H11 M7,10.5 H10 "
        + "M2.5,7 L4.5,8.5 L2.5,10 M15.5,7 L13.5,8.5 L15.5,10");

    private static readonly Geometry TilesetGeometry = Geometry.Parse(
        "M2.5,2.5 H15.5 V15.5 H2.5 Z M6.8,2.5 V15.5 M11.2,2.5 V15.5 M2.5,6.8 H15.5 M2.5,11.2 H15.5");

    private static readonly Geometry SpriteAnimationGeometry = Geometry.Parse(
        "M2.5,3 H15.5 V15 H2.5 Z M2.5,6 H15.5 M2.5,12 H15.5 M6,3 V6 M12,3 V6 M6,12 V15 M12,12 V15 "
        + "M7.2,7.2 L11.3,9 L7.2,10.8 Z");

    private static readonly Geometry FileGeometry = Geometry.Parse(
        "M4,2.5 H11 L14,5.5 V15.5 H4 Z M10.5,2.5 V6 H14");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not AssetEntryKind kind)
        {
            return FileGeometry;
        }

        return kind switch
        {
            AssetEntryKind.Folder => FolderGeometry,
            AssetEntryKind.Script => ScriptGeometry,
            AssetEntryKind.Scene => SceneGeometry,
            AssetEntryKind.Texture => TextureGeometry,
            AssetEntryKind.Mesh => MeshGeometry,
            AssetEntryKind.Audio => AudioGeometry,
            AssetEntryKind.Material => MaterialGeometry,
            AssetEntryKind.Shader => ShaderGeometry,
            AssetEntryKind.PostEffect => PostEffectGeometry,
            AssetEntryKind.Prefab => PrefabGeometry,
            AssetEntryKind.InputMap => InputMapGeometry,
            AssetEntryKind.Tileset => TilesetGeometry,
            AssetEntryKind.SpriteAnimation => SpriteAnimationGeometry,
            _ => FileGeometry
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
