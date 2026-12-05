using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.ViewModels;

// the expandable 32-layer editor behind a layer mask field; every toggle, All and None
// submits the whole new mask through the owning field so validation and undo stay in one place
public sealed partial class LayerMaskEditorViewModel : ObservableObject
{
    private const uint AllLayers = uint.MaxValue;
    private const uint NoLayers = 0u;

    private readonly ComponentFieldViewModel owner;

    [ObservableProperty]
    private bool isExpanded;

    internal LayerMaskEditorViewModel(ComponentFieldViewModel owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        this.owner = owner;

        List<LayerToggleViewModel> layers = new();
        for (int layer = 0; layer <= ColliderComponent.MaximumLayer; layer += 1)
        {
            layers.Add(new LayerToggleViewModel(this, layer));
        }

        Layers = layers;
    }

    public IReadOnlyList<LayerToggleViewModel> Layers { get; }

    public uint Mask => (uint)owner.Field.Read();

    public string Summary => ComponentFieldText.FormatLayerMask(Mask);

    public LayerToggleViewModel Layer(int layer)
    {
        return Layers[layer];
    }

    [RelayCommand]
    private void SelectAll()
    {
        owner.SubmitValue(AllLayers);
    }

    [RelayCommand]
    private void SelectNone()
    {
        owner.SubmitValue(NoLayers);
    }

    internal bool IsLayerIncluded(int layer)
    {
        uint bit = LayerBit(layer);
        return (Mask & bit) != 0;
    }

    internal void SetLayerIncluded(int layer, bool included)
    {
        uint bit = LayerBit(layer);
        uint updated = included ? Mask | bit : Mask & ~bit;
        owner.SubmitValue(updated);
    }

    internal void Refresh()
    {
        OnPropertyChanged(nameof(Mask));
        OnPropertyChanged(nameof(Summary));
        foreach (LayerToggleViewModel layer in Layers)
        {
            layer.Refresh();
        }
    }

    private static uint LayerBit(int layer)
    {
        return 1u << layer;
    }
}
