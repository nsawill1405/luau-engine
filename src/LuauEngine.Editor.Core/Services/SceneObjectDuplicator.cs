using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.Services;

public static class SceneObjectDuplicator
{
    public static SceneObject DuplicateSubtree(SceneDocument document, SceneObject source, string cloneName)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(source);

        SceneObject clone = document.CreateObject(cloneName, source.ParentId);
        CopyComponents(source, clone);
        document.MoveAfter(clone.Id, source.Id);
        CopyChildren(document, source, clone);
        return clone;
    }

    private static void CopyChildren(SceneDocument document, SceneObject source, SceneObject clone)
    {
        // materialized because creating copies appends to the list GetChildren reads from
        List<SceneObject> sourceChildren = document.GetChildren(source.Id).ToList();
        foreach (SceneObject sourceChild in sourceChildren)
        {
            SceneObject childClone = document.CreateObject(sourceChild.Name, clone.Id);
            CopyComponents(sourceChild, childClone);
            CopyChildren(document, sourceChild, childClone);
        }
    }

    private static void CopyComponents(SceneObject source, SceneObject clone)
    {
        foreach (EngineComponent component in source.Components)
        {
            clone.AddComponent(component.Clone());
        }
    }
}
