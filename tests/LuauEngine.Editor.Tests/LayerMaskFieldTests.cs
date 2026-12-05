using System.Reflection;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class LayerMaskFieldTests
{
    private const string Crate = InspectorTestScene.CrateName;
    private const string BoxCollider = "Box Collider";
    private const string CollidesWith = nameof(ColliderComponent.CollidesWith);
    private const int LayerCount = ColliderComponent.MaximumLayer + 1;

    [Fact]
    public void EveryColliderMaskUsesTheLayerMaskEditorAndEveryLayerUsesTheLayerPicker()
    {
        IEnumerable<Type> colliderTypes = typeof(EngineComponent).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && IsCollider(type));
        int checkedMasks = 0;
        foreach (Type colliderType in colliderTypes)
        {
            EngineComponent collider = (EngineComponent)Activator.CreateInstance(colliderType)!;
            IReadOnlyList<ComponentField> fields = ComponentFieldCatalog.For(collider);
            PropertyInfo[] properties = colliderType.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            foreach (PropertyInfo property in properties.Where(property => property.PropertyType == typeof(uint)))
            {
                ComponentField field = fields.Single(candidate => candidate.PropertyName == property.Name);
                Assert.Equal(ComponentFieldKind.LayerMask, field.Kind);
                checkedMasks += 1;
            }

            const string layerName = nameof(ColliderComponent.Layer);
            ComponentField layer = fields.Single(candidate => candidate.PropertyName == layerName);
            Assert.Equal(ComponentFieldKind.Layer, layer.Kind);
            Assert.Equal(Enumerable.Range(0, LayerCount).Cast<object>(), layer.Options);
        }

        // box, sphere and capsule in 3D, box and circle in 2D
        Assert.Equal(5, checkedMasks);
    }

    [Fact]
    public void MaskSummaryNamesEverythingNothingOrTheIncludedLayers()
    {
        Assert.Equal("Everything", ComponentFieldText.FormatLayerMask(uint.MaxValue));
        Assert.Equal("Nothing", ComponentFieldText.FormatLayerMask(0u));
        Assert.Equal("0, 1, 4", ComponentFieldText.FormatLayerMask(0b10011u));
        Assert.Equal("31", ComponentFieldText.FormatLayerMask(1u << 31));
    }

    [Fact]
    public async Task LayerTogglesRoundTripThroughTheDocumentAndSceneSerializer()
    {
        using TempSceneFile file = new();
        MainWindowViewModel viewModel = await InspectorTestScene.OpenAsync(file);
        InspectorTestScene.Select(viewModel, Crate);
        LayerMaskEditorViewModel mask = MaskEditor(viewModel, BoxCollider);

        mask.Layer(3).IsChecked = false;
        mask.Layer(31).IsChecked = false;

        uint expected = uint.MaxValue & ~(1u << 3) & ~(1u << 31);
        Assert.Equal(expected, mask.Mask);
        Assert.False(mask.Layer(3).IsChecked);
        Assert.True(mask.Layer(4).IsChecked);
        Assert.Equal(expected, Collider<BoxColliderComponent>(viewModel.Document, Crate).CollidesWith);
        SceneDocument loaded = SceneSerializer.Deserialize(SceneSerializer.Serialize(viewModel.Document));
        Assert.Equal(expected, Collider<BoxColliderComponent>(loaded, Crate).CollidesWith);

        InspectorTestScene.Select(viewModel, InspectorTestScene.Disc2DName);
        LayerMaskEditorViewModel mask2D = MaskEditor(viewModel, "Circle Collider 2D");
        mask2D.SelectNoneCommand.Execute(null);
        mask2D.Layer(2).IsChecked = true;
        Assert.Equal("2", mask2D.Summary);
        SceneDocument loaded2D = SceneSerializer.Deserialize(SceneSerializer.Serialize(viewModel.Document));
        CircleCollider2DComponent disc = Collider2D<CircleCollider2DComponent>(loaded2D, InspectorTestScene.Disc2DName);
        Assert.Equal(1u << 2, disc.CollidesWith);
        Assert.Equal(0, InspectorTestScene.WarningCount(viewModel));
    }

    [Fact]
    public async Task AllAndNoneSetEveryLayer()
    {
        using TempSceneFile file = new();
        MainWindowViewModel viewModel = await InspectorTestScene.OpenAsync(file);
        InspectorTestScene.Select(viewModel, Crate);
        LayerMaskEditorViewModel mask = MaskEditor(viewModel, BoxCollider);

        mask.SelectNoneCommand.Execute(null);

        Assert.Equal(0u, mask.Mask);
        Assert.Equal("Nothing", mask.Summary);
        Assert.All(mask.Layers, layer => Assert.False(layer.IsChecked));

        mask.SelectAllCommand.Execute(null);

        Assert.Equal(uint.MaxValue, mask.Mask);
        Assert.Equal("Everything", InspectorTestScene.Field(viewModel, BoxCollider, CollidesWith).Text);
        Assert.All(mask.Layers, layer => Assert.True(layer.IsChecked));
        Assert.Equal(LayerCount, mask.Layers.Count);
        Assert.Equal("Layer 31", mask.Layers[31].Label);
    }

    [Fact]
    public async Task SeveralTogglesOnOneMaskUndoAsOneStep()
    {
        using TempSceneFile file = new();
        MainWindowViewModel viewModel = await InspectorTestScene.OpenAsync(file);
        InspectorTestScene.Select(viewModel, Crate);
        LayerMaskEditorViewModel mask = MaskEditor(viewModel, BoxCollider);
        ComponentFieldViewModel layer = InspectorTestScene.Field(
            viewModel,
            BoxCollider,
            nameof(ColliderComponent.Layer));

        layer.SelectedOption = 5;
        mask.Layer(0).IsChecked = false;
        mask.Layer(1).IsChecked = false;
        mask.SelectNoneCommand.Execute(null);
        mask.Layer(7).IsChecked = true;

        BoxColliderComponent box = Collider<BoxColliderComponent>(viewModel.Document, Crate);
        Assert.Equal(5, box.Layer);
        Assert.Equal(1u << 7, box.CollidesWith);
        Assert.Equal("Undo Edit Box Collider Collides with", viewModel.UndoMenuText);

        viewModel.UndoCommand.Execute(null);

        BoxColliderComponent restored = Collider<BoxColliderComponent>(viewModel.Document, Crate);
        Assert.Equal(uint.MaxValue, restored.CollidesWith);
        Assert.Equal(5, restored.Layer);
        Assert.Equal("Undo Edit Box Collider Layer", viewModel.UndoMenuText);
    }

    [Fact]
    public async Task MaskEditsAreRejectedWhilePlaying()
    {
        using TempSceneFile file = new();
        MainWindowViewModel viewModel = await InspectorTestScene.OpenAsync(file);
        InspectorTestScene.Select(viewModel, Crate);
        LayerMaskEditorViewModel mask = MaskEditor(viewModel, BoxCollider);
        viewModel.TogglePlayCommand.Execute(null);
        Assert.True(viewModel.IsPlaying);

        mask.Layer(2).IsChecked = false;
        mask.SelectNoneCommand.Execute(null);

        Assert.Equal(uint.MaxValue, Collider<BoxColliderComponent>(viewModel.Document, Crate).CollidesWith);
        Assert.True(mask.Layer(2).IsChecked);
        Assert.Equal("Everything", mask.Summary);
        Assert.Contains("while playing", InspectorTestScene.LastWarning(viewModel));
        viewModel.TogglePlayCommand.Execute(null);
        Assert.False(viewModel.IsDirty);
    }

    private static bool IsCollider(Type type)
    {
        return type.IsSubclassOf(typeof(ColliderComponent)) || type.IsSubclassOf(typeof(Collider2DComponent));
    }

    private static LayerMaskEditorViewModel MaskEditor(MainWindowViewModel viewModel, string componentName)
    {
        ComponentFieldViewModel field = InspectorTestScene.Field(viewModel, componentName, CollidesWith);
        return field.MaskEditor!;
    }

    private static T Collider<T>(SceneDocument document, string objectName) where T : ColliderComponent
    {
        SceneObject sceneObject = document.Objects.First(candidate => candidate.Name == objectName);
        return sceneObject.GetComponent<T>()!;
    }

    private static T Collider2D<T>(SceneDocument document, string objectName) where T : Collider2DComponent
    {
        SceneObject sceneObject = document.Objects.First(candidate => candidate.Name == objectName);
        return sceneObject.GetComponent<T>()!;
    }
}
