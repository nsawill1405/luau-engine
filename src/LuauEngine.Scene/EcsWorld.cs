using System.Diagnostics.CodeAnalysis;

namespace LuauEngine.Scene;

public sealed class EcsWorld
{
    private readonly HashSet<Entity> _entities = new();
    private readonly Dictionary<Type, Dictionary<Entity, EngineComponent>> _components = new();
    private int _nextEntityId = 1;

    public IReadOnlyCollection<Entity> Entities => _entities;

    public Entity CreateEntity()
    {
        var entity = new Entity(_nextEntityId++);
        _entities.Add(entity);
        return entity;
    }

    public void DestroyEntity(Entity entity)
    {
        if (!_entities.Remove(entity))
        {
            return;
        }

        foreach (var components in _components.Values)
        {
            components.Remove(entity);
        }
    }

    public void AddComponent<T>(Entity entity, T component) where T : EngineComponent
    {
        ArgumentNullException.ThrowIfNull(component);
        RequireEntity(entity);

        var componentType = component.GetType();
        var components = GetComponentStore(componentType);
        if (components.ContainsKey(entity))
        {
            throw new InvalidOperationException($"Entity already has component {componentType.Name}.");
        }

        components.Add(entity, component);
    }

    public T GetComponent<T>(Entity entity) where T : EngineComponent
    {
        if (TryGetComponent(entity, out T? component))
        {
            return component;
        }

        throw new InvalidOperationException($"Entity does not have component {typeof(T).Name}.");
    }

    public bool TryGetComponent<T>(Entity entity, [NotNullWhen(true)] out T? component) where T : EngineComponent
    {
        component = null;
        if (!_entities.Contains(entity) || !_components.TryGetValue(typeof(T), out var components))
        {
            return false;
        }

        if (!components.TryGetValue(entity, out var value))
        {
            return false;
        }

        component = (T)value;
        return true;
    }

    public IEnumerable<(Entity Entity, T Component)> Query<T>() where T : EngineComponent
    {
        if (!_components.TryGetValue(typeof(T), out var components))
        {
            yield break;
        }

        foreach (var pair in components)
        {
            if (_entities.Contains(pair.Key))
            {
                yield return (pair.Key, (T)pair.Value);
            }
        }
    }

    public IEnumerable<(Entity Entity, TFirst First, TSecond Second)> Query<TFirst, TSecond>()
        where TFirst : EngineComponent
        where TSecond : EngineComponent
    {
        foreach (var (entity, first) in Query<TFirst>())
        {
            if (TryGetComponent(entity, out TSecond? second))
            {
                yield return (entity, first, second);
            }
        }
    }

    private Dictionary<Entity, EngineComponent> GetComponentStore(Type type)
    {
        if (!_components.TryGetValue(type, out var components))
        {
            components = new Dictionary<Entity, EngineComponent>();
            _components.Add(type, components);
        }

        return components;
    }

    private void RequireEntity(Entity entity)
    {
        if (!_entities.Contains(entity))
        {
            throw new InvalidOperationException($"Entity {entity.Id} does not exist.");
        }
    }
}
