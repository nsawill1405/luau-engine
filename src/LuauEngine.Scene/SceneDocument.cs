namespace LuauEngine.Scene;

public sealed class SceneDocument
{
    public const int CurrentFormatVersion = 1;

    private readonly List<SceneObject> _objects = new();

    public IReadOnlyList<SceneObject> Objects => _objects;

    public SceneObject CreateObject(string name, SceneObjectId? parentId = null)
    {
        var sceneObject = new SceneObject(SceneObjectId.New(), name, parentId);
        AddObject(sceneObject);
        return sceneObject;
    }

    public void AddObject(SceneObject sceneObject)
    {
        ArgumentNullException.ThrowIfNull(sceneObject);
        if (_objects.Any(existing => existing.Id == sceneObject.Id))
        {
            throw new InvalidOperationException("Scene object IDs must be unique.");
        }

        _objects.Add(sceneObject);
    }

    public IEnumerable<SceneObject> GetChildren(SceneObjectId? parentId)
    {
        return _objects.Where(sceneObject => sceneObject.ParentId == parentId);
    }

    public SceneObject? FindObject(SceneObjectId id)
    {
        return _objects.FirstOrDefault(sceneObject => sceneObject.Id == id);
    }

    public void Reparent(SceneObjectId objectId, SceneObjectId? parentId)
    {
        var sceneObject = FindObject(objectId) ?? throw new InvalidOperationException("Scene object was not found.");
        sceneObject.SetParent(parentId);
        SceneValidator.Validate(this);
    }

    public int RemoveObject(SceneObjectId objectId)
    {
        if (FindObject(objectId) == null)
        {
            throw new InvalidOperationException("Scene object was not found.");
        }

        HashSet<SceneObjectId> removedIds = CollectSubtreeIds(objectId);
        int removedCount = _objects.RemoveAll(sceneObject => removedIds.Contains(sceneObject.Id));
        return removedCount;
    }

    public void MoveAfter(SceneObjectId objectId, SceneObjectId anchorId)
    {
        if (objectId == anchorId)
        {
            throw new InvalidOperationException("A scene object cannot be moved after itself.");
        }

        SceneObject sceneObject = FindObject(objectId)
            ?? throw new InvalidOperationException("Scene object was not found.");
        SceneObject anchor = FindObject(anchorId)
            ?? throw new InvalidOperationException("Anchor scene object was not found.");
        if (sceneObject.ParentId != anchor.ParentId)
        {
            throw new InvalidOperationException("A scene object can only be moved after a sibling.");
        }

        _objects.Remove(sceneObject);
        int anchorIndex = _objects.IndexOf(anchor);
        _objects.Insert(anchorIndex + 1, sceneObject);
    }

    public void MoveBefore(SceneObjectId objectId, SceneObjectId anchorId)
    {
        if (objectId == anchorId)
        {
            throw new InvalidOperationException("A scene object cannot be moved before itself.");
        }

        SceneObject sceneObject = FindObject(objectId)
            ?? throw new InvalidOperationException("Scene object was not found.");
        SceneObject anchor = FindObject(anchorId)
            ?? throw new InvalidOperationException("Anchor scene object was not found.");
        if (sceneObject.ParentId != anchor.ParentId)
        {
            throw new InvalidOperationException("A scene object can only be moved before a sibling.");
        }

        _objects.Remove(sceneObject);
        int anchorIndex = _objects.IndexOf(anchor);
        _objects.Insert(anchorIndex, sceneObject);
    }

    internal void AddDeserializedObject(SceneObject sceneObject)
    {
        _objects.Add(sceneObject);
    }

    private HashSet<SceneObjectId> CollectSubtreeIds(SceneObjectId rootId)
    {
        HashSet<SceneObjectId> subtreeIds = new() { rootId };
        Queue<SceneObjectId> pending = new();
        pending.Enqueue(rootId);
        while (pending.Count > 0)
        {
            SceneObjectId parentId = pending.Dequeue();
            foreach (SceneObject child in GetChildren(parentId))
            {
                if (subtreeIds.Add(child.Id))
                {
                    pending.Enqueue(child.Id);
                }
            }
        }

        return subtreeIds;
    }
}
