using System.Globalization;
using Avalonia.Headless.XUnit;
using LuauEngine.Editor.Converters;
using LuauEngine.Editor.Core.Models;
using Xunit;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class EditorIconConverterTests
{
    [AvaloniaFact]
    public void EverySceneNodeKindHasGeometryAndBrush()
    {
        SceneNodeKindGeometryConverter geometryConverter = new();
        SceneNodeKindBrushConverter brushConverter = new();
        foreach (SceneNodeKind kind in Enum.GetValues<SceneNodeKind>())
        {
            Assert.NotNull(geometryConverter.Convert(kind, typeof(object), null, CultureInfo.InvariantCulture));
            Assert.NotNull(brushConverter.Convert(kind, typeof(object), null, CultureInfo.InvariantCulture));
        }
    }

    [AvaloniaFact]
    public void EveryAssetEntryKindHasGeometryAndBrush()
    {
        AssetEntryGeometryConverter geometryConverter = new();
        AssetEntryBrushConverter brushConverter = new();
        foreach (AssetEntryKind kind in Enum.GetValues<AssetEntryKind>())
        {
            Assert.NotNull(geometryConverter.Convert(kind, typeof(object), null, CultureInfo.InvariantCulture));
            Assert.NotNull(brushConverter.Convert(kind, typeof(object), null, CultureInfo.InvariantCulture));
        }
    }
}
