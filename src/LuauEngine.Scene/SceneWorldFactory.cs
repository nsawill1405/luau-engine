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

    // runtime spawning: creates fresh entities for every object in the prefab, wired into the same
    // hierarchy, with the transform overrides applied to the root. per-player templates are skipped
    // exactly like in CreateUnvalidatedWorld so a prefab never materializes one by accident
    public static Entity InstantiatePrefab(
        EcsWorld world,
        SceneDocument prefab,
        Vector3? positionOverride = null,
        Vector3? rotationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(prefab);

        var entities = new Dictionary<SceneObjectId, Entity>();
        foreach (var sceneObject in prefab.Objects)
        {
            if (sceneObject.Components.Any(component => component is NetworkPlayerComponent))
            {
                continue;
            }

            entities.Add(sceneObject.Id, world.CreateEntity());
        }

        Entity? root = null;
        foreach (var sceneObject in prefab.Objects)
        {
            if (!entities.TryGetValue(sceneObject.Id, out var entity))
            {
                continue;
            }

            world.AddComponent(entity, new NameComponent(sceneObject.Name));
            world.AddComponent(entity, new SceneObjectReferenceComponent(sceneObject.Id));
            if (sceneObject.ParentId != null && entities.TryGetValue(sceneObject.ParentId.Value, out var parent))
            {
                world.AddComponent(entity, new HierarchyComponent(parent));
            }

            foreach (var component in sceneObject.Components)
            {
                world.AddComponent(entity, component.Clone());
            }

            if (sceneObject.ParentId == null && root == null)
            {
                root = entity;
            }
        }

        if (root == null)
        {
            throw new InvalidOperationException("The prefab document has no root object.");
        }

        if ((positionOverride != null || rotationOverride != null) &&
            world.TryGetComponent(root.Value, out TransformComponent? rootTransform))
        {
            if (positionOverride != null)
            {
                rootTransform.Position = positionOverride.Value;
            }

            if (rotationOverride != null)
            {
                rootTransform.RotationDegrees = rotationOverride.Value;
            }
        }

        return root.Value;
    }
}
