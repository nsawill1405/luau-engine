using LuauEngine.Assets;
using LuauEngine.Scene;
using SceneVector2 = LuauEngine.Scene.Vector2;
using SceneVector3 = LuauEngine.Scene.Vector3;

namespace LuauEngine.Editor.Core.Models;

// one editable property of a component instance; the read and write lambdas close over that instance.
// values are boxed by kind: Number double, Integer long, Boolean bool, Text/Color/AssetReference string,
// Enum the enum value, Vector2 and Vector3 the scene vector structs, Layer int, LayerMask uint.
public sealed class ComponentField
{
    private readonly Func<object> read;
    private readonly Action<object> write;

    private ComponentField(
        ComponentFieldKind kind,
        string propertyName,
        string label,
        Func<object> read,
        Action<object> write)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        Kind = kind;
        PropertyName = propertyName;
        Label = label;
        this.read = read;
        this.write = write;
    }

    public ComponentFieldKind Kind { get; }

    // the component property this field edits, used for undo grouping and coverage checks
    public string PropertyName { get; }

    public string Label { get; }

    public double? Minimum { get; private init; }

    public double? Maximum { get; private init; }

    public IReadOnlyList<object> Options { get; private init; } = Array.Empty<object>();

    public AssetType? AssetType { get; private init; }

    public object Read()
    {
        return read();
    }

    public void Write(object value)
    {
        ArgumentNullException.ThrowIfNull(value);
        write(value);
    }

    public static ComponentField Number(
        string propertyName,
        string label,
        Func<double> getter,
        Action<double> setter,
        double? minimum = null,
        double? maximum = null)
    {
        return new ComponentField(
            ComponentFieldKind.Number,
            propertyName,
            label,
            () => getter(),
            value => setter((double)value))
        {
            Minimum = minimum,
            Maximum = maximum
        };
    }

    public static ComponentField Integer(
        string propertyName,
        string label,
        Func<long> getter,
        Action<long> setter,
        long minimum,
        long maximum)
    {
        return new ComponentField(
            ComponentFieldKind.Integer,
            propertyName,
            label,
            () => getter(),
            value => setter((long)value))
        {
            Minimum = minimum,
            Maximum = maximum
        };
    }

    public static ComponentField Boolean(string propertyName, string label, Func<bool> getter, Action<bool> setter)
    {
        return new ComponentField(
            ComponentFieldKind.Boolean,
            propertyName,
            label,
            () => getter(),
            value => setter((bool)value));
    }

    public static ComponentField Text(string propertyName, string label, Func<string> getter, Action<string> setter)
    {
        return new ComponentField(
            ComponentFieldKind.Text,
            propertyName,
            label,
            () => getter(),
            value => setter((string)value));
    }

    public static ComponentField Enum<TEnum>(
        string propertyName,
        string label,
        Func<TEnum> getter,
        Action<TEnum> setter)
        where TEnum : struct, System.Enum
    {
        TEnum[] values = System.Enum.GetValues<TEnum>();
        List<object> options = new();
        foreach (TEnum option in values)
        {
            options.Add(option);
        }

        return new ComponentField(
            ComponentFieldKind.Enum,
            propertyName,
            label,
            () => getter(),
            value => setter((TEnum)value))
        {
            Options = options
        };
    }

    public static ComponentField Vector2(
        string propertyName,
        string label,
        Func<SceneVector2> getter,
        Action<SceneVector2> setter)
    {
        return new ComponentField(
            ComponentFieldKind.Vector2,
            propertyName,
            label,
            () => getter(),
            value => setter((SceneVector2)value));
    }

    public static ComponentField Vector3(
        string propertyName,
        string label,
        Func<SceneVector3> getter,
        Action<SceneVector3> setter)
    {
        return new ComponentField(
            ComponentFieldKind.Vector3,
            propertyName,
            label,
            () => getter(),
            value => setter((SceneVector3)value));
    }

    public static ComponentField Color(string propertyName, string label, Func<string> getter, Action<string> setter)
    {
        return new ComponentField(
            ComponentFieldKind.Color,
            propertyName,
            label,
            () => getter(),
            value => setter((string)value));
    }

    public static ComponentField AssetReference(
        string propertyName,
        string label,
        AssetType assetType,
        Func<string> getter,
        Action<string> setter)
    {
        return new ComponentField(
            ComponentFieldKind.AssetReference,
            propertyName,
            label,
            () => getter(),
            value => setter((string)value))
        {
            AssetType = assetType
        };
    }

    // a single collider layer index, picked from Options (0 to 31)
    public static ComponentField Layer(string propertyName, string label, Func<int> getter, Action<int> setter)
    {
        List<object> options = new();
        for (int layer = 0; layer <= ColliderComponent.MaximumLayer; layer += 1)
        {
            options.Add(layer);
        }

        return new ComponentField(
            ComponentFieldKind.Layer,
            propertyName,
            label,
            () => getter(),
            value => setter((int)value))
        {
            Minimum = 0,
            Maximum = ColliderComponent.MaximumLayer,
            Options = options
        };
    }

    // a 32-bit mask with one bit per layer, bit n set means layer n is included
    public static ComponentField LayerMask(string propertyName, string label, Func<uint> getter, Action<uint> setter)
    {
        return new ComponentField(
            ComponentFieldKind.LayerMask,
            propertyName,
            label,
            () => getter(),
            value => setter((uint)value));
    }
}
