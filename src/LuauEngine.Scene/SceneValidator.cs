namespace LuauEngine.Scene;

public static class SceneValidator
{
    public static void Validate(SceneDocument scene)
    {
        ArgumentNullException.ThrowIfNull(scene);

        AudioComponentValidator.Validate(scene);

        var ids = new HashSet<SceneObjectId>();
        foreach (var sceneObject in scene.Objects)
        {
            if (!ids.Add(sceneObject.Id))
            {
                throw new SceneSerializationException($"Duplicate scene object ID '{sceneObject.Id.Value}'.");
            }

            if (string.IsNullOrWhiteSpace(sceneObject.Name))
            {
                throw new SceneSerializationException("Scene object names cannot be empty.");
            }

            if (sceneObject.ParentId == sceneObject.Id)
            {
                throw new SceneSerializationException($"Scene object '{sceneObject.Name}' cannot parent itself.");
            }

            var componentTypes = new HashSet<Type>();
            foreach (var component in sceneObject.Components)
            {
                if (!componentTypes.Add(component.GetType()))
                {
                    throw new SceneSerializationException(
                        $"Scene object '{sceneObject.Name}' has duplicate component {component.GetType().Name}.");
                }

                if (component is NameComponent ||
                    component is HierarchyComponent ||
                    component is ColorTintComponent ||
                    component is NetworkIdentityComponent ||
                    component is NetworkSpawnComponent ||
                    component is SceneObjectReferenceComponent)
                {
                    throw new SceneSerializationException(
                        $"{component.GetType().Name} is runtime-generated and cannot be serialized in scene objects.");
                }
            }

            PhysicsComponentValidator.Validate(sceneObject);
            Physics2DComponentValidator.Validate(sceneObject);
            CameraComponentValidator.Validate(sceneObject);
            GuiComponentValidator.Validate(sceneObject);
            LightComponentValidator.Validate(sceneObject);
            ParticleEmitterValidator.Validate(sceneObject);
            ValidateTilemap(sceneObject);
            ValidateSpriteAnimator(sceneObject);
        }

        int networkPlayerCount = 0;
        foreach (var sceneObject in scene.Objects)
        {
            if (!sceneObject.Components.Any(component => component is NetworkPlayerComponent))
            {
                continue;
            }

            networkPlayerCount++;
            if (networkPlayerCount > 1)
            {
                throw new SceneSerializationException(
                    "At most one scene object can have a NetworkPlayerComponent.");
            }

            if (!sceneObject.Components.Any(component => component is NetworkReplicationComponent))
            {
                throw new SceneSerializationException(
                    $"Scene object '{sceneObject.Name}' has a NetworkPlayerComponent " +
                    "but no NetworkReplicationComponent.");
            }
        }

        foreach (var sceneObject in scene.Objects)
        {
            NetworkReplicationComponent? replication = sceneObject.Components
                .OfType<NetworkReplicationComponent>()
                .FirstOrDefault();
            if (replication is not null &&
                (!double.IsFinite(replication.MaxOwnerSpeed) || replication.MaxOwnerSpeed <= 0.0))
            {
                throw new SceneSerializationException(
                    $"Scene object '{sceneObject.Name}' has a MaxOwnerSpeed that is not finite and positive.");
            }
        }

        foreach (var sceneObject in scene.Objects)
        {
            ScriptComponent? script = sceneObject.Components.OfType<ScriptComponent>().FirstOrDefault();
            if (script is null)
            {
                continue;
            }

            foreach (KeyValuePair<string, ScriptFieldValue> entry in script.Properties)
            {
                if (string.IsNullOrWhiteSpace(entry.Key))
                {
                    throw new SceneSerializationException(
                        $"Scene object '{sceneObject.Name}' has a script property with an empty name.");
                }

                ArgumentNullException.ThrowIfNull(entry.Value);
                if (entry.Value.Kind == ScriptFieldKind.Number && !double.IsFinite(entry.Value.NumberValue))
                {
                    throw new SceneSerializationException(
                        $"Scene object '{sceneObject.Name}' script property '{entry.Key}' is not finite.");
                }

                if (entry.Value.Kind == ScriptFieldKind.Vector3 &&
                    (!double.IsFinite(entry.Value.VectorValue.X) ||
                     !double.IsFinite(entry.Value.VectorValue.Y) ||
                     !double.IsFinite(entry.Value.VectorValue.Z)))
                {
                    throw new SceneSerializationException(
                        $"Scene object '{sceneObject.Name}' script property '{entry.Key}' is not finite.");
                }

                if (entry.Value.Kind == ScriptFieldKind.String && entry.Value.StringValue is null)
                {
                    throw new SceneSerializationException(
                        $"Scene object '{sceneObject.Name}' script property '{entry.Key}' has a null string.");
                }
            }
        }

        foreach (var sceneObject in scene.Objects)
        {
            if (sceneObject.ParentId != null && !ids.Contains(sceneObject.ParentId.Value))
            {
                throw new SceneSerializationException(
                    $"Scene object '{sceneObject.Name}' references missing parent " +
                    $"'{sceneObject.ParentId.Value.Value}'.");
            }

            var seen = new HashSet<SceneObjectId>();
            var current = sceneObject.ParentId;
            while (current != null)
            {
                if (!seen.Add(current.Value))
                {
                    throw new SceneSerializationException(
                        $"Scene object '{sceneObject.Name}' has a cyclic parent hierarchy.");
                }

                current = scene.FindObject(current.Value)?.ParentId;
            }
        }
    }
    private static void ValidateSpriteAnimator(SceneObject sceneObject)
    {
        SpriteAnimatorComponent? animator = sceneObject.Components
            .OfType<SpriteAnimatorComponent>()
            .FirstOrDefault();
        if (animator is null)
        {
            return;
        }

        if (sceneObject.Components.Any(component => component is SpriteRendererComponent))
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' cannot have both " +
                "SpriteRendererComponent and SpriteAnimatorComponent.");
        }

        if (!double.IsFinite(animator.Speed) || animator.Speed < 0.0)
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has a sprite animation speed that is not finite and non-negative.");
        }

        if (!string.IsNullOrWhiteSpace(animator.InitialClip) && animator.InitialClip != animator.InitialClip.Trim())
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has a sprite animation clip name with surrounding whitespace.");
        }
    }

    private static void ValidateTilemap(SceneObject sceneObject)
    {
        TilemapComponent? tilemap = sceneObject.Components.OfType<TilemapComponent>().FirstOrDefault();
        if (tilemap is null)
        {
            return;
        }

        if (tilemap.Width <= 0 || tilemap.Height <= 0)
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has a tilemap size that is not positive.");
        }

        if (!double.IsFinite(tilemap.CellSize) || tilemap.CellSize <= 0.0)
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has a tilemap cell size that is not finite and positive.");
        }

        if (tilemap.Tiles.Length != tilemap.Width * tilemap.Height)
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' tilemap tile count does not equal width times height.");
        }

        if (tilemap.Tiles.Any(tile => tile < 0))
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' tilemap contains a negative tile id.");
        }

        if (tilemap.CollisionLayer < 0 || tilemap.CollisionLayer > ColliderComponent.MaximumLayer)
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' tilemap collision layer must be between 0 and 31.");
        }
    }

}
