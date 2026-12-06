namespace LuauEngine.Scene;

// scene-level prefab operations: extract a subtree into a standalone document, and instantiate
// a prefab document into another document with freshly remapped ids
public static class PrefabUtility
{
    public static SceneDocument ExtractSubtree(SceneDocument source, SceneObjectId rootId)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.FindObject(rootId) is null)
        {
            throw new InvalidOperationException($"Scene object '{rootId.Value}' is not in the source document.");
        }

        var included = new HashSet<SceneObjectId>();
        CollectSubtree(source, rootId, included);

        var prefab = new SceneDocument();
        foreach (SceneObject sceneObject in source.Objects)
        {
            if (!included.Contains(sceneObject.Id))
            {
                continue;
            }

            var copy = new SceneObject(sceneObject.Id, sceneObject.Name, sceneObject.ParentId);
            foreach (EngineComponent component in sceneObject.Components)
            {
                copy.AddComponent(component.Clone());
            }

            if (sceneObject.Id == rootId)
            {
                copy.SetParent(null);
            }

            prefab.AddObject(copy);
        }

        SceneValidator.Validate(prefab);
        return prefab;
    }

    public static SceneObjectId InstantiateIntoDocument(
        SceneDocument target,
        SceneDocument prefab,
        SceneObjectId? parentId = null,
        Vector3? positionOverride = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(prefab);
        if (parentId is not null && target.FindObject(parentId.Value) is null)
        {
            throw new InvalidOperationException(
                $"Parent scene object '{parentId.Value.Value}' is not in the target document.");
        }

        var idMap = new Dictionary<SceneObjectId, SceneObjectId>();
        foreach (SceneObject sceneObject in prefab.Objects)
        {
            idMap[sceneObject.Id] = SceneObjectId.New();
        }

        SceneObjectId? firstRootId = null;
        foreach (SceneObject sceneObject in prefab.Objects)
        {
            SceneObjectId newId = idMap[sceneObject.Id];
            SceneObjectId? newParentId = null;
            if (sceneObject.ParentId is not null)
            {
                newParentId = idMap[sceneObject.ParentId.Value];
            }

            bool isRoot = sceneObject.ParentId is null;
            if (isRoot)
            {
                newParentId = parentId;
            }

            var copy = new SceneObject(newId, sceneObject.Name, newParentId);
            foreach (EngineComponent component in sceneObject.Components)
            {
                copy.AddComponent(component.Clone());
            }

            if (isRoot && positionOverride is not null)
            {
                TransformComponent? transform = copy.GetComponent<TransformComponent>();
                if (transform is not null)
                {
                    transform.Position = positionOverride.Value;
                }
            }

            target.AddObject(copy);
            if (isRoot && firstRootId is null)
            {
                firstRootId = newId;
            }
        }

        if (firstRootId is null)
        {
            throw new InvalidOperationException("The prefab document has no root object.");
        }

        SceneValidator.Validate(target);
        return firstRootId.Value;
    }

    private static void CollectSubtree(SceneDocument source, SceneObjectId rootId, HashSet<SceneObjectId> included)
    {
        included.Add(rootId);
        foreach (SceneObject child in source.GetChildren(rootId))
        {
            CollectSubtree(source, child.Id, included);
        }
    }
}
