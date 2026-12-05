using System.Text;
using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed class NetworkSpawnRegistry
{
    private readonly Dictionary<string, IReadOnlyList<EngineComponent>> _templates = new(StringComparer.Ordinal);

    public void Register(string spawnKey, IEnumerable<EngineComponent> components)
    {
        if (string.IsNullOrWhiteSpace(spawnKey))
        {
            throw new ArgumentException("Spawn key cannot be null, empty, or whitespace.", nameof(spawnKey));
        }

        var keyByteCount = Encoding.UTF8.GetByteCount(spawnKey);
        if (keyByteCount > TransformReplicationMessages.MaxSpawnKeyBytes)
        {
            throw new ArgumentException(
                $"Spawn key cannot exceed {TransformReplicationMessages.MaxSpawnKeyBytes} UTF-8 bytes.",
                nameof(spawnKey));
        }

        if (_templates.ContainsKey(spawnKey))
        {
            throw new ArgumentException($"Spawn key '{spawnKey}' is already registered.", nameof(spawnKey));
        }

        ArgumentNullException.ThrowIfNull(components);
        var templateComponents = components.ToList();
        ValidateTemplateComponents(templateComponents);
        _templates.Add(spawnKey, templateComponents.Select(component => component.Clone()).ToList());
    }

    public bool Contains(string spawnKey)
    {
        ArgumentNullException.ThrowIfNull(spawnKey);
        return _templates.ContainsKey(spawnKey);
    }

    public Entity Instantiate(EcsWorld world, string spawnKey)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!_templates.TryGetValue(spawnKey, out var templateComponents))
        {
            throw new NetworkReplicationException($"Spawn key '{spawnKey}' is not registered.");
        }

        var entity = world.CreateEntity();
        foreach (var templateComponent in templateComponents)
        {
            world.AddComponent(entity, templateComponent.Clone());
        }

        world.AddComponent(entity, new NetworkSpawnComponent(spawnKey));
        return entity;
    }

    private static void ValidateTemplateComponents(IReadOnlyCollection<EngineComponent> components)
    {
        var componentTypes = new HashSet<Type>();
        var hasTransform = false;
        var hasTransformReplication = false;
        foreach (var component in components)
        {
            if (component == null)
            {
                throw new ArgumentException("Spawn template components cannot be null.", nameof(components));
            }

            if (!componentTypes.Add(component.GetType()))
            {
                throw new ArgumentException(
                    $"Spawn template has duplicate component {component.GetType().Name}.",
                    nameof(components));
            }

            if (component is NetworkIdentityComponent ||
                component is NetworkSpawnComponent ||
                component is SceneObjectReferenceComponent ||
                component is HierarchyComponent)
            {
                throw new ArgumentException(
                    $"{component.GetType().Name} is runtime-generated and cannot be registered in a spawn template.",
                    nameof(components));
            }

            if (component is TransformComponent)
            {
                hasTransform = true;
            }

            if (component is NetworkReplicationComponent { ReplicateTransform: true })
            {
                hasTransformReplication = true;
            }
        }

        if (!hasTransform)
        {
            throw new ArgumentException("Spawn template requires a TransformComponent.", nameof(components));
        }

        if (!hasTransformReplication)
        {
            throw new ArgumentException(
                "Spawn template requires a NetworkReplicationComponent with ReplicateTransform enabled.",
                nameof(components));
        }
    }
}
