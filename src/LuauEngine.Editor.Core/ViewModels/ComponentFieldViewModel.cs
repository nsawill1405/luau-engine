using CommunityToolkit.Mvvm.ComponentModel;
using LuauEngine.Assets;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.ViewModels;

// wraps one component field for two-way binding; every setter parses, then hands the value to the host
// and reads the stored value back, so a rejected edit snaps the box back to what the document holds
public sealed class ComponentFieldViewModel : ObservableObject
{
    private readonly IComponentFieldHost host;

    internal ComponentFieldViewModel(
        SceneNode node,
        SceneComponent component,
        ComponentField field,
        IComponentFieldHost host)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(host);
        Node = node;
        Component = component;
        Field = field;
        this.host = host;
        AssetOptions = LoadAssetOptions();
        if (field.Kind == ComponentFieldKind.LayerMask)
        {
            MaskEditor = new LayerMaskEditorViewModel(this);
        }
    }

    public SceneNode Node { get; }

    public SceneComponent Component { get; }

    public ComponentField Field { get; }

    public ComponentFieldKind Kind => Field.Kind;

    public string Label => Field.Label;

    public IReadOnlyList<object> Options => Field.Options;

    public IReadOnlyList<AssetItem> AssetOptions { get; }

    public bool HasAssetOptions => AssetOptions.Count > 0;

    // only set for layer mask fields
    public LayerMaskEditorViewModel? MaskEditor { get; }

    public string Text
    {
        get => ComponentFieldText.Format(Field.Kind, Field.Read());
        set => SubmitText(value);
    }

    public bool IsChecked
    {
        get => Field.Kind == ComponentFieldKind.Boolean && (bool)Field.Read();
        set => Submit(value);
    }

    public object? SelectedOption
    {
        get
        {
            bool hasOptions = Field.Kind == ComponentFieldKind.Enum || Field.Kind == ComponentFieldKind.Layer;
            return hasOptions ? Field.Read() : null;
        }
        set
        {
            if (value is null)
            {
                Refresh();
                return;
            }

            Submit(value);
        }
    }

    public AssetItem? SelectedAsset
    {
        get
        {
            string currentId = Text;
            return AssetOptions.FirstOrDefault(asset => asset.WriteValue == currentId);
        }
        set
        {
            if (value is null)
            {
                Refresh();
                return;
            }

            Submit(value.WriteValue);
        }
    }

    // shown next to colour fields; falls back to black when the stored text is not a hex colour
    public string SwatchHex
    {
        get
        {
            string text = Text;
            return ComponentFieldText.IsHexColor(text) ? text : "#000000";
        }
    }

    public string XText
    {
        get => ComponentFieldText.FormatAxis(Field.Read(), 0);
        set => SubmitAxis(0, value);
    }

    public string YText
    {
        get => ComponentFieldText.FormatAxis(Field.Read(), 1);
        set => SubmitAxis(1, value);
    }

    public string ZText
    {
        get => ComponentFieldText.FormatAxis(Field.Read(), 2);
        set => SubmitAxis(2, value);
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(IsChecked));
        OnPropertyChanged(nameof(SelectedOption));
        OnPropertyChanged(nameof(SelectedAsset));
        OnPropertyChanged(nameof(SwatchHex));
        OnPropertyChanged(nameof(XText));
        OnPropertyChanged(nameof(YText));
        OnPropertyChanged(nameof(ZText));
        MaskEditor?.Refresh();
    }

    internal void SubmitValue(object value)
    {
        Submit(value);
    }

    private void SubmitText(string? text)
    {
        string rawText = text ?? string.Empty;
        bool parsed = ComponentFieldText.TryParse(Field, rawText, out object? value, out string reason);
        if (!parsed)
        {
            Reject(reason);
            return;
        }

        Submit(value!);
    }

    private void SubmitAxis(int axis, string? text)
    {
        string rawText = text ?? string.Empty;
        bool parsed = ComponentFieldText.TryParseFiniteNumber(rawText, out double axisValue, out string reason);
        if (!parsed)
        {
            Reject(reason);
            return;
        }

        object current = Field.Read();
        object updated = current switch
        {
            Vector2 vector2 => ComponentFieldText.WithAxis(vector2, axis, axisValue),
            Vector3 vector3 => ComponentFieldText.WithAxis(vector3, axis, axisValue),
            _ => throw new InvalidOperationException($"Field {Field.Label} is not a vector.")
        };
        Submit(updated);
    }

    private void Submit(object value)
    {
        host.CommitFieldEdit(this, value);
        Refresh();
    }

    private void Reject(string reason)
    {
        host.RejectFieldEdit(this, reason);
        Refresh();
    }

    private IReadOnlyList<AssetItem> LoadAssetOptions()
    {
        if (Field.AssetType is null)
        {
            return Array.Empty<AssetItem>();
        }

        List<AssetItem> options = new();
        if (Field.AssetType.Value == AssetType.Mesh)
        {
            foreach ((string id, string label) in Rendering.BuiltInMeshes.PrimitiveIds)
            {
                options.Add(new AssetItem(
                    AssetId.New(), AssetType.Mesh, label, "Built-in Mesh", id, writeValue: id));
            }
        }

        options.AddRange(host.AssetsOfType(Field.AssetType.Value));
        return options;
    }
}
