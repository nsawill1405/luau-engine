using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class EditorPhysicsSceneTests
{
    [Fact]
    public async Task OpeningSceneWithPhysicsShowsPhysicsComponents()
    {
        using TempSceneFile file = new();
        SceneDocument document = new();
        SceneObject crate = document.CreateObject("Crate");
        crate.AddComponent(new TransformComponent());
        crate.AddComponent(new BoxColliderComponent());
        crate.AddComponent(new RigidbodyComponent { Mass = 3.0 });
        File.WriteAllText(file.Path, SceneSerializer.Serialize(document));
        FakeSceneFileDialog dialog = new() { OpenPath = file.Path };
        MainWindowViewModel viewModel = new(dialog);

        await viewModel.OpenSceneCommand.ExecuteAsync(null);

        SceneNode crateNode = Assert.Single(viewModel.RootNodes[0].Children);
        List<string> componentNames = new();
        foreach (SceneComponent component in crateNode.Components)
        {
            componentNames.Add(component.Name);
        }

        Assert.Equal(new[] { "Transform", "Box Collider", "Rigidbody" }, componentNames);
    }
}
