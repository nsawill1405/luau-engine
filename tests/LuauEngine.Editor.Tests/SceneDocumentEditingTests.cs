using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SceneDocumentEditingTests
{
    [Fact]
    public void RemoveObjectRemovesDescendantsAndReturnsCount()
    {
        SceneDocument scene = new();
        SceneObject keep = scene.CreateObject("Keep");
        SceneObject parent = scene.CreateObject("Parent");
        SceneObject child = scene.CreateObject("Child", parent.Id);
        scene.CreateObject("Grandchild", child.Id);

        int removedCount = scene.RemoveObject(parent.Id);

        Assert.Equal(3, removedCount);
        Assert.Single(scene.Objects);
        Assert.Same(keep, scene.Objects[0]);
    }

    [Fact]
    public void RemoveObjectThrowsForMissingId()
    {
        SceneDocument scene = new();
        scene.CreateObject("Object");

        Assert.Throws<InvalidOperationException>(() => scene.RemoveObject(SceneObjectId.New()));
    }

    [Fact]
    public void MoveAfterPlacesObjectDirectlyAfterAnchor()
    {
        SceneDocument scene = new();
        SceneObject first = scene.CreateObject("First");
        SceneObject second = scene.CreateObject("Second");
        SceneObject third = scene.CreateObject("Third");

        scene.MoveAfter(third.Id, first.Id);

        List<string> names = new();
        foreach (SceneObject sceneObject in scene.GetChildren(null))
        {
            names.Add(sceneObject.Name);
        }

        Assert.Equal(new[] { "First", "Third", "Second" }, names);
        Assert.Same(second, scene.Objects[2]);
    }

    [Fact]
    public void MoveAfterThrowsWhenObjectsAreNotSiblings()
    {
        SceneDocument scene = new();
        SceneObject parent = scene.CreateObject("Parent");
        SceneObject child = scene.CreateObject("Child", parent.Id);
        SceneObject other = scene.CreateObject("Other");

        Assert.Throws<InvalidOperationException>(() => scene.MoveAfter(child.Id, other.Id));
    }

    [Fact]
    public void MoveAfterThrowsForMissingObjectOrAnchor()
    {
        SceneDocument scene = new();
        SceneObject existing = scene.CreateObject("Existing");

        Assert.Throws<InvalidOperationException>(() => scene.MoveAfter(SceneObjectId.New(), existing.Id));
        Assert.Throws<InvalidOperationException>(() => scene.MoveAfter(existing.Id, SceneObjectId.New()));
    }

    [Fact]
    public void MoveAfterThrowsWhenAnchorIsTheObject()
    {
        SceneDocument scene = new();
        SceneObject existing = scene.CreateObject("Existing");

        Assert.Throws<InvalidOperationException>(() => scene.MoveAfter(existing.Id, existing.Id));
    }

    [Fact]
    public void MoveBeforePlacesObjectDirectlyBeforeAnchor()
    {
        SceneDocument scene = new();
        SceneObject first = scene.CreateObject("First");
        scene.CreateObject("Second");
        SceneObject third = scene.CreateObject("Third");

        scene.MoveBefore(third.Id, first.Id);

        List<string> names = scene.GetChildren(null).Select(sceneObject => sceneObject.Name).ToList();
        Assert.Equal(new[] { "Third", "First", "Second" }, names);
    }

    [Fact]
    public void MoveBeforeThrowsForNonSiblingsMissingObjectsOrItself()
    {
        SceneDocument scene = new();
        SceneObject parent = scene.CreateObject("Parent");
        SceneObject child = scene.CreateObject("Child", parent.Id);
        SceneObject other = scene.CreateObject("Other");

        Assert.Throws<InvalidOperationException>(() => scene.MoveBefore(child.Id, other.Id));
        Assert.Throws<InvalidOperationException>(() => scene.MoveBefore(SceneObjectId.New(), other.Id));
        Assert.Throws<InvalidOperationException>(() => scene.MoveBefore(other.Id, SceneObjectId.New()));
        Assert.Throws<InvalidOperationException>(() => scene.MoveBefore(other.Id, other.Id));
    }
}
