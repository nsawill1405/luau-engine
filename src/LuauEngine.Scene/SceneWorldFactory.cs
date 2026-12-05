namespace LuauEngine.Scene;

public static class SceneWorldFactory
{
    public static EcsWorld CreateWorld(SceneDocument scene)
    {
        SceneValidator.Validate(scene);
        return CreateUnvalidatedWorld(scene);
    }

    // for previews of a document that may be mid-edit: component values are not checked, and parent cycles are
    // left for the reader to detect. duplicate ids and missing parents still throw InvalidOperationException.
    public static EcsWorld CreateUnvalidatedWorld(SceneDocument scene)
    {
        ArgumentNullException.ThrowIfNull(scene);

        var world = new EcsWorld();
        var entities = new Dictionary<SceneObjectId, Entity>();
        foreach (var sceneObject in scene.Objects)
        {
            // per-player templates are only ever spawned per peer at runtime, never instantiated directly
            if (sceneObject.Components.Any(component => component is NetworkPlayerComponent))
            {
                continue;
            }

            if (entities.ContainsKey(sceneObject.Id))
            {
                throw new InvalidOperationException($"Duplicate scene object ID '{sceneObject.Id.Value}'.");
            }

            entities.Add(sceneObject.Id, world.CreateEntity());
        }

        foreach (var sceneObject in scene.Objects)
        {
            if (!entities.ContainsKey(sceneObject.Id))
            {
                // per-player templates have no entity; see the loop above
                continue;
            }

            var entity = entities[sceneObject.Id];
            world.AddComponent(entity, new NameComponent(sceneObject.Name));
            world.AddComponent(entity, new SceneObjectReferenceComponent(sceneObject.Id));
            if (sceneObject.ParentId != null)
            {
                if (!entities.TryGetValue(sceneObject.ParentId.Value, out var parent))
                {
                    throw new InvalidOperationException(
                        $"Scene object '{sceneObject.Name}' has a parent that is not in the scene.");
                }

                world.AddComponent(entity, new HierarchyComponent(parent));
            }

            foreach (var component in sceneObject.Components)
            {
                world.AddComponent(entity, component.Clone());
            }
        }

        return world;
    }
}
