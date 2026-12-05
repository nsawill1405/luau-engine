using LuauEngine.Assets;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class ComponentFieldEditingTests
{
    private const string Crate = InspectorTestScene.CrateName;
    private const string Camera = InspectorTestScene.CameraName;

    [Fact]
    public async Task EachFieldKindEditsTheDocumentAndSurvivesSaveAndLoad()
    {
        using TempSceneFile file = new();
        MainWindowViewModel viewModel = await InspectorTestScene.OpenAsync(file);
        string assetId = AssetId.New().ToString();

        InspectorTestScene.Select(viewModel, InspectorTestScene.CameraName);
        InspectorTestScene.Field(viewModel, "Camera", nameof(CameraComponent.FieldOfViewDegrees)).Text = "75";
        InspectorTestScene.Field(viewModel, "Camera", nameof(CameraComponent.Projection)).SelectedOption =
            CameraProjection.Orthographic;
        InspectorTestScene.Select(viewModel, "Sprite");
        InspectorTestScene.Field(viewModel, "Sprite", nameof(SpriteRendererComponent.SortingOrder)).Text = "-3";
        InspectorTestScene.Field(viewModel, "Sprite", nameof(SpriteRendererComponent.SpriteAssetId)).Text = assetId;
        InspectorTestScene.Select(viewModel, "Light");
        InspectorTestScene.Field(viewModel, "Light", nameof(LightComponent.Color)).Text = "ff8800";
        InspectorTestScene.Select(viewModel, InspectorTestScene.CrateName);
        InspectorTestScene.Field(viewModel, "Rigidbody", nameof(RigidbodyComponent.UseGravity)).IsChecked = false;
        ComponentFieldViewModel size = InspectorTestScene.Field(
            viewModel,
            "Box Collider",
            nameof(BoxColliderComponent.Size));
        size.YText = "2.5";
        InspectorTestScene.Select(viewModel, InspectorTestScene.Crate2DName);
        ComponentFieldViewModel offset = InspectorTestScene.Field(
            viewModel,
            "Box Collider 2D",
            nameof(Collider2DComponent.Offset));
        offset.XText = "-1.5";

        Assert.Equal(0, InspectorTestScene.WarningCount(viewModel));
        Assert.True(viewModel.IsDirty);
        SceneDocument loaded = SceneSerializer.Deserialize(SceneSerializer.Serialize(viewModel.Document));
        CameraComponent camera = Component<CameraComponent>(loaded, InspectorTestScene.CameraName);
        Assert.Equal(75.0, camera.FieldOfViewDegrees);
        Assert.Equal(CameraProjection.Orthographic, camera.Projection);
        SpriteRendererComponent sprite = Component<SpriteRendererComponent>(loaded, "Sprite");
        Assert.Equal(-3, sprite.SortingOrder);
        Assert.Equal(assetId, sprite.SpriteAssetId);
        Assert.Equal("#FF8800", Component<LightComponent>(loaded, "Light").Color);
        Assert.False(Component<RigidbodyComponent>(loaded, InspectorTestScene.CrateName).UseGravity);
        BoxColliderComponent box = Component<BoxColliderComponent>(loaded, InspectorTestScene.CrateName);
        Assert.Equal(new Vector3(1.0, 2.5, 1.0), box.Size);
        BoxCollider2DComponent box2D = Component<BoxCollider2DComponent>(loaded, InspectorTestScene.Crate2DName);
        Assert.Equal(new Vector2(-1.5, 0.0), box2D.Offset);
    }

    [Fact]
    public async Task RepeatedEditsToOneFieldUndoAsOneStep()
    {
        using TempSceneFile file = new();
        MainWindowViewModel viewModel = await InspectorTestScene.OpenAsync(file);
        InspectorTestScene.Select(viewModel, InspectorTestScene.CameraName);
        int versionBefore = viewModel.SceneVersion;
        ComponentFieldViewModel fieldOfView = InspectorTestScene.Field(
            viewModel,
            "Camera",
            nameof(CameraComponent.FieldOfViewDegrees));

        fieldOfView.Text = "70";
        fieldOfView.Text = "80";
        fieldOfView.Text = "90";
        InspectorTestScene.Field(viewModel, "Camera", nameof(CameraComponent.FarClip)).Text = "500";

        Assert.True(viewModel.SceneVersion > versionBefore);
        Assert.Equal("Undo Edit Camera Far clip", viewModel.UndoMenuText);
        viewModel.UndoCommand.Execute(null);
        Assert.Equal(90.0, DocumentCamera(viewModel).FieldOfViewDegrees);

        viewModel.UndoCommand.Execute(null);

        CameraComponent camera = DocumentCamera(viewModel);
        Assert.Equal(60.0, camera.FieldOfViewDegrees);
        Assert.Equal(1000.0, camera.FarClip);
        Assert.False(viewModel.UndoCommand.CanExecute(null));
        Assert.False(viewModel.IsDirty);
        ComponentFieldViewModel rebuiltField = InspectorTestScene.Field(
            viewModel,
            "Camera",
            nameof(CameraComponent.FieldOfViewDegrees));
        Assert.Equal("60", rebuiltField.Text);

        viewModel.RedoCommand.Execute(null);

        Assert.Equal(90.0, DocumentCamera(viewModel).FieldOfViewDegrees);
    }

    [Theory]
    [InlineData(Crate, "Rigidbody", nameof(RigidbodyComponent.Mass), "-2", "it must be at least 0")]
    [InlineData(Crate, "Rigidbody", nameof(RigidbodyComponent.Mass), "0", "mass must be positive")]
    [InlineData(Camera, "Camera", nameof(CameraComponent.FarClip), "0.05", "greater than the near clip")]
    [InlineData(Camera, "Camera", nameof(CameraComponent.NearClip), "NaN", "finite number")]
    [InlineData(Camera, "Camera", nameof(CameraComponent.NearClip), "abc", "not a number")]
    [InlineData("Sprite", "Sprite", nameof(SpriteRendererComponent.SortingOrder), "1.5", "not a whole number")]
    [InlineData("Light", "Light", nameof(LightComponent.Color), "#12", "not a #RRGGBB color")]
    [InlineData("Script", "Luau Script", nameof(ScriptComponent.ScriptAssetId), "not-an-id", "not an asset id")]
    public async Task InvalidValuesRevertAndWarn(
        string objectName,
        string componentName,
        string propertyName,
        string text,
        string expectedReason)
    {
        using TempSceneFile file = new();
        MainWindowViewModel viewModel = await InspectorTestScene.OpenAsync(file);
        InspectorTestScene.Select(viewModel, objectName);
        ComponentFieldViewModel field = InspectorTestScene.Field(viewModel, componentName, propertyName);
        string textBefore = field.Text;
        string sceneBefore = SceneSerializer.Serialize(viewModel.Document);

        field.Text = text;

        Assert.Equal(textBefore, field.Text);
        Assert.Equal(sceneBefore, SceneSerializer.Serialize(viewModel.Document));
        Assert.False(viewModel.IsDirty);
        Assert.False(viewModel.UndoCommand.CanExecute(null));
        string warning = InspectorTestScene.LastWarning(viewModel);
        Assert.Contains(componentName + " " + field.Label, warning);
        Assert.Contains(expectedReason, warning);
    }

    [Fact]
    public async Task InvalidVectorAxisRevertsAndWarns()
    {
        using TempSceneFile file = new();
        MainWindowViewModel viewModel = await InspectorTestScene.OpenAsync(file);
        InspectorTestScene.Select(viewModel, InspectorTestScene.CrateName);
        ComponentFieldViewModel size = InspectorTestScene.Field(
            viewModel,
            "Box Collider",
            nameof(BoxColliderComponent.Size));

        size.XText = "-1";

        Assert.Equal("1", size.XText);
        BoxColliderComponent box = Component<BoxColliderComponent>(viewModel.Document, InspectorTestScene.CrateName);
        Assert.Equal(Vector3.One, box.Size);
        Assert.Contains("Box Collider Size", InspectorTestScene.LastWarning(viewModel));
    }

    [Fact]
    public void EditsAreBlockedWhilePlaying()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.SelectedNode = viewModel.RootNodes[0].Children[0];
        ComponentFieldViewModel fieldOfView = InspectorTestScene.Field(
            viewModel,
            "Camera",
            nameof(CameraComponent.FieldOfViewDegrees));
        viewModel.TogglePlayCommand.Execute(null);
        Assert.True(viewModel.IsPlaying);
        string sceneBefore = SceneSerializer.Serialize(viewModel.Document);

        fieldOfView.Text = "90";

        Assert.Equal("60", fieldOfView.Text);
        Assert.Equal(sceneBefore, SceneSerializer.Serialize(viewModel.Document));
        Assert.Contains("while playing", InspectorTestScene.LastWarning(viewModel));
        Assert.False(viewModel.CanEditScene);

        viewModel.TogglePlayCommand.Execute(null);
    }

    private static CameraComponent DocumentCamera(MainWindowViewModel viewModel)
    {
        return Component<CameraComponent>(viewModel.Document, InspectorTestScene.CameraName);
    }

    private static T Component<T>(SceneDocument document, string objectName) where T : EngineComponent
    {
        SceneObject sceneObject = document.Objects.First(candidate => candidate.Name == objectName);
        return sceneObject.GetComponent<T>()!;
    }
}
