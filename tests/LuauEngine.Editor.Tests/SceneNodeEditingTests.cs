using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.Services;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SceneNodeEditingTests
{
    [Fact]
    public void RenameWritesThroughToSceneObjectAndMarksDirty()
    {
        MainWindowViewModel viewModel = CreateViewModel();
        SceneNode camera = viewModel.RootNodes[0].Children[0];

        camera.Name = "Overhead Camera";

        Assert.Equal("Overhead Camera", camera.RequireSceneObject().Name);
        Assert.True(viewModel.IsDirty);
        Assert.Equal("Untitled •", viewModel.SceneFileStatusText);
        Assert.Equal("Luau Engine Editor — Untitled •", viewModel.WindowTitle);
    }

    [Fact]
    public void RenameRejectsBlankNamesAndRaisesPropertyChanged()
    {
        MainWindowViewModel viewModel = CreateViewModel();
        SceneNode camera = viewModel.RootNodes[0].Children[0];
        List<string> changedProperties = new();
        camera.PropertyChanged += (_, args) => changedProperties.Add(args.PropertyName ?? string.Empty);

        camera.Name = "   ";
        camera.Name = string.Empty;

        Assert.Equal("Main Camera", camera.Name);
        Assert.Equal("Main Camera", camera.RequireSceneObject().Name);
        Assert.Equal(2, changedProperties.Count(property => property == nameof(SceneNode.Name)));
        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public void TransformEditWritesComponentVectorAndMarksDirty()
    {
        MainWindowViewModel viewModel = CreateViewModel();
        SceneNode camera = viewModel.RootNodes[0].Children[0];
        TransformComponent transform = camera.RequireSceneObject().GetComponent<TransformComponent>()!;

        camera.Transform.PositionX = 2.5;
        camera.Transform.RotationY = 45.0;
        camera.Transform.ScaleZ = 3.0;

        Assert.Equal(new Vector3(2.5, 4.0, -8.0), transform.Position);
        double starterPitch = StarterSceneFactory.CameraPitchDegrees();
        Assert.Equal(new Vector3(starterPitch, 45.0, 0.0), transform.RotationDegrees);
        Assert.Equal(new Vector3(1.0, 1.0, 3.0), transform.Scale);
        Assert.True(viewModel.IsDirty);
    }

    [Fact]
    public void TransformEditRaisesPropertyChangedForTheEditedAxis()
    {
        MainWindowViewModel viewModel = CreateViewModel();
        TransformState transform = viewModel.RootNodes[0].Children[0].Transform;
        List<string> changedProperties = new();
        transform.PropertyChanged += (_, args) => changedProperties.Add(args.PropertyName ?? string.Empty);

        transform.PositionY = 10.0;
        transform.PositionY = 10.0;

        Assert.Equal(new[] { nameof(TransformState.PositionY) }, changedProperties);
    }

    [Fact]
    public void StarterSceneMatchesExpectedObjects()
    {
        MainWindowViewModel viewModel = CreateViewModel();
        SceneNode root = viewModel.RootNodes[0];

        List<string> names = new();
        List<SceneNodeKind> kinds = new();
        foreach (SceneNode child in root.Children)
        {
            names.Add(child.Name);
            kinds.Add(child.Kind);
        }

        Assert.Equal(new[] { "Main Camera", "Sun", "Ground", "Player", "HUD" }, names);
        SceneNodeKind[] expectedKinds =
        {
            SceneNodeKind.Camera,
            SceneNodeKind.DirectionalLight,
            SceneNodeKind.Mesh,
            SceneNodeKind.Mesh,
            SceneNodeKind.Sprite
        };
        Assert.Equal(expectedKinds, kinds);
        Assert.Equal(12.0, root.Children[2].Transform.ScaleX);
        Assert.Equal(1.0, root.Children[3].Transform.PositionY);
        Assert.True(root.Children[3].HasComponent<ScriptComponent>());
    }

    [Fact]
    public void AddScriptComponentAddsScriptAndDisablesCommand()
    {
        MainWindowViewModel viewModel = CreateViewModel();
        SceneNode camera = viewModel.RootNodes[0].Children[0];
        viewModel.SelectedNode = camera;
        Assert.True(viewModel.AddScriptComponentCommand.CanExecute(null));

        viewModel.AddScriptComponentCommand.Execute(null);

        Assert.NotNull(camera.RequireSceneObject().GetComponent<ScriptComponent>());
        Assert.Contains(camera.Components, component => component.Component is ScriptComponent);
        Assert.Equal("Luau Script", camera.Components[^1].Name);
        Assert.Equal("Scripting", camera.Components[^1].Category);
        Assert.False(viewModel.AddScriptComponentCommand.CanExecute(null));
        Assert.True(viewModel.IsDirty);
    }

    [Fact]
    public void AddScriptComponentIsDisabledForObjectsWithAScript()
    {
        MainWindowViewModel viewModel = CreateViewModel();

        viewModel.SelectedNode = viewModel.RootNodes[0].Children[3];

        Assert.False(viewModel.AddScriptComponentCommand.CanExecute(null));
    }

    [Fact]
    public void ComponentsDescribeEachEngineComponent()
    {
        SceneComponent replication = SceneComponent.Describe(new NetworkReplicationComponent());
        SceneComponent transform = SceneComponent.Describe(new TransformComponent());

        Assert.Equal("Network Replication", replication.Name);
        Assert.Equal("Network", replication.Category);
        Assert.Equal("Transform", transform.Name);
        Assert.Equal("Core", transform.Category);
    }

    [Fact]
    public void ComponentsDescribePhysicsComponents()
    {
        SceneComponent rigidbody = SceneComponent.Describe(new RigidbodyComponent());
        SceneComponent box = SceneComponent.Describe(new BoxColliderComponent());
        SceneComponent sphere = SceneComponent.Describe(new SphereColliderComponent());
        SceneComponent capsule = SceneComponent.Describe(new CapsuleColliderComponent());

        Assert.Equal("Rigidbody", rigidbody.Name);
        Assert.Equal("Box Collider", box.Name);
        Assert.Equal("Sphere Collider", sphere.Name);
        Assert.Equal("Capsule Collider", capsule.Name);
        Assert.All(new[] { rigidbody, box, sphere, capsule }, component => Assert.Equal("Physics", component.Category));
    }

    [Fact]
    public void ComponentsDescribePhysics2DComponents()
    {
        SceneComponent rigidbody = SceneComponent.Describe(new Rigidbody2DComponent());
        SceneComponent box = SceneComponent.Describe(new BoxCollider2DComponent());
        SceneComponent circle = SceneComponent.Describe(new CircleCollider2DComponent());

        Assert.Equal("Rigidbody 2D", rigidbody.Name);
        Assert.Equal("Box Collider 2D", box.Name);
        Assert.Equal("Circle Collider 2D", circle.Name);
        Assert.All(new[] { rigidbody, box, circle }, component => Assert.Equal("Physics 2D", component.Category));
    }

    [Fact]
    public void ComponentsDescribeAudioComponents()
    {
        SceneComponent audioSource = SceneComponent.Describe(new AudioSourceComponent());
        SceneComponent audioListener = SceneComponent.Describe(new AudioListenerComponent());

        Assert.Equal("Audio Source", audioSource.Name);
        Assert.Equal("Audio", audioSource.Category);
        Assert.Equal("Audio Listener", audioListener.Name);
        Assert.Equal("Audio", audioListener.Category);
    }

    [Fact]
    public void SceneNodeRequiresATransformComponent()
    {
        SceneObject sceneObject = new(SceneObjectId.New(), "Bare");

        Assert.Throws<InvalidOperationException>(() => new SceneNode(sceneObject));
    }

    private static MainWindowViewModel CreateViewModel()
    {
        return new MainWindowViewModel(new FakeSceneFileDialog());
    }
}
