namespace LuauEngine.Scene;

public sealed class SceneObject
{
    private readonly List<EngineComponent> _components = new();

    public SceneObject(SceneObjectId id, string name, SceneObjectId? parentId = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Scene object name cannot be empty.", nameof(name));
        }

        Id = id;
        Name = name;
        ParentId = parentId;
    }

    public SceneObjectId Id { get; }

    public string Name { get; set; }

    public SceneObjectId? ParentId { get; private set; }

    public IReadOnlyList<EngineComponent> Components => _components;

    public void AddComponent(EngineComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        if (_components.Any(existing => existing.GetType() == component.GetType()))
        {
            throw new InvalidOperationException($"Scene object already has component {component.GetType().Name}.");
        }

        _components.Add(component);
    }

    public bool RemoveComponent(EngineComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        return _components.Remove(component);
    }

    public T? GetComponent<T>() where T : EngineComponent
    {
        return _components.OfType<T>().FirstOrDefault();
    }

    internal void SetParent(SceneObjectId? parentId)
    {
        ParentId = parentId;
    }

    internal void AddSerializedComponent(EngineComponent component)
    {
        _components.Add(component);
    }
}
