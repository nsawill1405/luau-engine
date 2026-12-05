using LuauEngine.Scene;
using SceneVector3 = LuauEngine.Scene.Vector3;

namespace LuauEngine.Editor.Tests;

internal static class RenderTestScene
{
    public static SceneObject AddObject(
        SceneDocument document,
        string name,
        SceneVector3 position,
        SceneObjectId? parentId = null)
    {
        SceneObject sceneObject = document.CreateObject(name, parentId);
        sceneObject.AddComponent(new TransformComponent { Position = position });
        return sceneObject;
    }

    public static TransformComponent TransformOf(SceneObject sceneObject)
    {
        TransformComponent? transform = sceneObject.GetComponent<TransformComponent>();
        if (transform is null)
        {
            throw new InvalidOperationException("Test object '" + sceneObject.Name + "' has no transform.");
        }

        return transform;
    }
}
