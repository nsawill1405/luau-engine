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

    internal void AddDeserializedObject(SceneObject sceneObject)
    {
        _objects.Add(sceneObject);
    }
}
