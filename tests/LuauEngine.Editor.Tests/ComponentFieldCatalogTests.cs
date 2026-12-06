using System.Reflection;
using LuauEngine.Assets;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class ComponentFieldCatalogTests
{
    private const int DescribableComponentCount = 23;

    [Fact]
    public void CatalogListsEveryPublicSettablePropertyOfEveryDescribableComponent()
    {
        List<EngineComponent> components = CreateDescribableComponents();
        Assert.Equal(DescribableComponentCount, components.Count);

        foreach (EngineComponent component in components)
        {
            IReadOnlyList<ComponentField> fields = ComponentFieldCatalog.For(component);
            List<string> fieldNames = fields.Select(field => field.PropertyName).Order().ToList();
            List<string> expectedNames = new();
            if (component is not TransformComponent)
            {
                expectedNames = SettablePropertyNames(component.GetType());
            }

            Assert.True(
                expectedNames.SequenceEqual(fieldNames),
                component.GetType().Name + " fields were [" + string.Join(", ", fieldNames) +
                "] but its settable properties are [" + string.Join(", ", expectedNames) + "].");
        }
    }

    [Fact]
    public void FieldKindsMatchPropertyTypes()
    {
        foreach (EngineComponent component in CreateDescribableComponents())
        {
            foreach (ComponentField field in ComponentFieldCatalog.For(component))
            {
                PropertyInfo property = component.GetType().GetProperty(field.PropertyName)!;
                ComponentFieldKind expectedKind = ExpectedKind(property);
                if (field.Kind == ComponentFieldKind.Color || field.Kind == ComponentFieldKind.AssetReference)
                {
                    Assert.Equal(typeof(string), property.PropertyType);
                    continue;
                }

                Assert.Equal(expectedKind, field.Kind);
            }
        }
    }

    [Fact]
    public void EveryFieldRoundTripsThroughTheDocumentAndSceneSerializer()
    {
        SceneDocument document = InspectorTestScene.Create();
        Dictionary<string, object> written = new();
        foreach (SceneObject sceneObject in document.Objects)
        {
            foreach (EngineComponent component in sceneObject.Components)
            {
                foreach (ComponentField field in ComponentFieldCatalog.For(component))
                {
                    object updated = DifferentValue(field);
                    field.Write(updated);
                    Assert.Equal(updated, field.Read());
                    written.Add(FieldKey(sceneObject, component, field), updated);
                }
            }
        }

        SceneValidator.Validate(document);
        SceneDocument loaded = SceneSerializer.Deserialize(SceneSerializer.Serialize(document));

        int checkedCount = 0;
        foreach (SceneObject sceneObject in loaded.Objects)
        {
            foreach (EngineComponent component in sceneObject.Components)
            {
                foreach (ComponentField field in ComponentFieldCatalog.For(component))
                {
                    object expected = written[FieldKey(sceneObject, component, field)];
                    Assert.Equal(expected, field.Read());
                    checkedCount += 1;
                }
            }
        }

        Assert.Equal(written.Count, checkedCount);
        HashSet<ComponentFieldKind> coveredKinds = new();
        foreach (SceneObject sceneObject in loaded.Objects)
        {
            foreach (EngineComponent component in sceneObject.Components)
            {
                coveredKinds.UnionWith(ComponentFieldCatalog.For(component).Select(field => field.Kind));
            }
        }

        Assert.Equal(Enum.GetValues<ComponentFieldKind>().Order(), coveredKinds.Order());
    }

    private static List<EngineComponent> CreateDescribableComponents()
    {
        List<EngineComponent> components = new();
        IEnumerable<Type> concreteTypes = typeof(EngineComponent).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(EngineComponent)) && !type.IsAbstract);
        foreach (Type type in concreteTypes)
        {
            // runtime-only components such as HierarchyComponent need constructor arguments and are never described
            if (type.GetConstructor(Type.EmptyTypes) is null)
            {
                continue;
            }

            EngineComponent component = (EngineComponent)Activator.CreateInstance(type)!;
            try
            {
                SceneComponent.Describe(component);
            }
            catch (ArgumentException)
            {
                continue;
            }

            components.Add(component);
        }

        return components;
    }

    private static List<string> SettablePropertyNames(Type type)
    {
        PropertyInfo[] properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);
        return properties
            .Where(property => property.SetMethod is not null && property.SetMethod.IsPublic)
            .Where(property => type != typeof(TilemapComponent) || property.Name != nameof(TilemapComponent.Tiles))
            .Where(property => type != typeof(SpriteAnimatorComponent) ||
                property.Name is not nameof(SpriteAnimatorComponent.ActiveClip)
                    and not nameof(SpriteAnimatorComponent.ActiveState)
                    and not nameof(SpriteAnimatorComponent.ActiveClipTime)
                    and not nameof(SpriteAnimatorComponent.ActiveFrame)
                    and not nameof(SpriteAnimatorComponent.RuntimePlaying)
                    and not nameof(SpriteAnimatorComponent.FinishedClip))
            .Select(property => property.Name)
            .Order()
            .ToList();
    }

    private static ComponentFieldKind ExpectedKind(PropertyInfo property)
    {
        Type type = property.PropertyType;
        if (type == typeof(double))
        {
            return ComponentFieldKind.Number;
        }

        // collider layers are indices and collides-with values are bit masks, each with its own editor
        if (type == typeof(int) && property.Name == nameof(ColliderComponent.Layer))
        {
            return ComponentFieldKind.Layer;
        }

        if (type == typeof(uint))
        {
            return ComponentFieldKind.LayerMask;
        }

        if (type == typeof(int))
        {
            return ComponentFieldKind.Integer;
        }

        if (type == typeof(bool))
        {
            return ComponentFieldKind.Boolean;
        }

        if (type.IsEnum)
        {
            return ComponentFieldKind.Enum;
        }

        if (type == typeof(Vector2))
        {
            return ComponentFieldKind.Vector2;
        }

        if (type == typeof(Vector3))
        {
            return ComponentFieldKind.Vector3;
        }

        return ComponentFieldKind.Text;
    }

    // picks a valid value that differs from the current one, staying inside the field's range
    private static object DifferentValue(ComponentField field)
    {
        object current = field.Read();
        switch (field.Kind)
        {
            case ComponentFieldKind.Number:
                double number = (double)current;
                if (field.Maximum is double maximum)
                {
                    double minimum = field.Minimum ?? 0.0;
                    return (minimum + maximum) / 2.0;
                }

                return number == 0.0 ? 1.0 : number * 2.0;
            case ComponentFieldKind.Integer:
                long whole = (long)current;
                long midpoint = ((long)field.Minimum!.Value + (long)field.Maximum!.Value) / 2;
                return midpoint == whole ? whole + 1 : midpoint;
            case ComponentFieldKind.Boolean:
                return !(bool)current;
            case ComponentFieldKind.Enum:
                int index = field.Options.ToList().IndexOf(current);
                return field.Options[(index + 1) % field.Options.Count];
            case ComponentFieldKind.Vector2:
                Vector2 vector2 = (Vector2)current;
                return new Vector2(vector2.X + 1.0, vector2.Y + 2.0);
            case ComponentFieldKind.Vector3:
                Vector3 vector3 = (Vector3)current;
                return new Vector3(vector3.X + 1.0, vector3.Y + 2.0, vector3.Z + 3.0);
            case ComponentFieldKind.Color:
                return "#336699";
            case ComponentFieldKind.AssetReference:
                return AssetId.New().ToString();
            case ComponentFieldKind.Layer:
                return ((int)current + 1) % (ColliderComponent.MaximumLayer + 1);
            case ComponentFieldKind.LayerMask:
                return (uint)current ^ 0b10110u;
            default:
                return current + " edited";
        }
    }

    private static string FieldKey(SceneObject sceneObject, EngineComponent component, ComponentField field)
    {
        return sceneObject.Id.Value + ":" + component.GetType().Name + ":" + field.PropertyName;
    }
}
