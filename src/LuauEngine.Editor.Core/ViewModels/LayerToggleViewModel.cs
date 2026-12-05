using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace LuauEngine.Editor.Core.ViewModels;

// one "Layer n" check box inside a layer mask editor
public sealed class LayerToggleViewModel : ObservableObject
{
    private readonly LayerMaskEditorViewModel editor;

    internal LayerToggleViewModel(LayerMaskEditorViewModel editor, int layer)
    {
        ArgumentNullException.ThrowIfNull(editor);
        this.editor = editor;
        Index = layer;
        Label = "Layer " + layer.ToString(CultureInfo.InvariantCulture);
    }

    public int Index { get; }

    public string Label { get; }

    public bool IsChecked
    {
        get => editor.IsLayerIncluded(Index);
        set => editor.SetLayerIncluded(Index, value);
    }

    internal void Refresh()
    {
        OnPropertyChanged(nameof(IsChecked));
    }
}
