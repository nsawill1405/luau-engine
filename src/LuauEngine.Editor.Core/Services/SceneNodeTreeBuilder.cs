using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.Services;

public static class SceneNodeTreeBuilder
{
    public static SceneNode BuildRoot(SceneDocument document, EventHandler editedHandler)
    {
        ArgumentNullException.ThrowIfNull(document);

        SceneNode root = SceneNode.CreateSceneRoot();
        foreach (SceneObject topLevelObject in document.GetChildren(null))
        {
            SceneNode child = BuildSubtree(document, topLevelObject, editedHandler);
            root.Children.Add(child);
        }

        return root;
    }

    public static SceneNode BuildSubtree(SceneDocument document, SceneObject sceneObject, EventHandler editedHandler)
    {
        ArgumentNullException.ThrowIfNull(document);

        SceneNode node = new(sceneObject);
        node.Edited += editedHandler;
        foreach (SceneObject childObject in document.GetChildren(sceneObject.Id))
        {
            SceneNode child = BuildSubtree(document, childObject, editedHandler);
            node.Children.Add(child);
        }

        return node;
    }
}
