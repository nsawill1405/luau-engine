using LuauEngine.Scene;

namespace LuauEngine.Mcp.Views;

public static class SceneViewBuilder
{
    public static SceneView Build(string relativePath, SceneDocument document)
    {
        List<SceneObjectView> objects = new();
        foreach (SceneObject sceneObject in document.Objects)
        {
            objects.Add(BuildObject(sceneObject));
        }

        return new SceneView(relativePath, objects);
    }

    public static SceneObjectView BuildObject(SceneObject sceneObject)
    {
        List<ComponentView> components = new();
        foreach (EngineComponent component in sceneObject.Components)
        {
            components.Add(BuildComponent(component));
        }

        string id = sceneObject.Id.Value.ToString();
        string? parentId = sceneObject.ParentId?.Value.ToString();
        return new SceneObjectView(id, sceneObject.Name, parentId, components);
    }

    private static ComponentView BuildComponent(EngineComponent component)
    {
        return component switch
        {
            TransformComponent transform => new TransformView(
                ToArray(transform.Position),
                ToArray(transform.RotationDegrees),
                ToArray(transform.Scale)),
            CameraComponent camera => new CameraView(
                camera.FieldOfViewDegrees,
                camera.NearClip,
                camera.FarClip,
                camera.Projection.ToString(),
                camera.OrthographicSize),
            LightComponent light => new LightView(light.Kind.ToString(), light.Color, light.Intensity),
            ParticleEmitterComponent emitter => new ParticleEmitterView(
                emitter.Enabled,
                emitter.EmissionRate,
                emitter.Lifetime,
                emitter.Speed,
                emitter.SpreadDegrees,
                emitter.StartSize,
                emitter.EndSize,
                emitter.StartColor,
                emitter.EndColor,
                emitter.Gravity,
                emitter.MaxParticles),
            MeshRendererComponent mesh => new MeshRendererView(mesh.MeshAssetId, mesh.MaterialAssetId),
            SpriteRendererComponent sprite => new SpriteRendererView(sprite.SpriteAssetId, sprite.SortingOrder),
            TilemapComponent tilemap => new TilemapView(
                tilemap.TilesetAssetId,
                tilemap.Width,
                tilemap.Height,
                tilemap.CellSize,
                tilemap.SortingOrder,
                tilemap.CollisionEnabled,
                tilemap.CollisionLayer,
                tilemap.CollisionMask,
                tilemap.Tiles.ToArray()),
            SpriteAnimatorComponent animator => new SpriteAnimatorView(
                animator.AnimationAssetId,
                animator.InitialClip,
                animator.AutoPlay,
                animator.Speed,
                animator.SortingOrder),
            ScriptComponent script => new ScriptView(script.ScriptAssetId),
            NetworkReplicationComponent replication => new NetworkReplicationView(
                replication.ReplicateTransform,
                replication.AssignToJoiningPeer),
            RigidbodyComponent rigidbody => PhysicsViewBuilder.BuildRigidbody(rigidbody),
            ColliderComponent collider => PhysicsViewBuilder.BuildCollider(collider),
            Rigidbody2DComponent rigidbody2D => Physics2DViewBuilder.BuildRigidbody(rigidbody2D),
            Collider2DComponent collider2D => Physics2DViewBuilder.BuildCollider(collider2D),
            AudioSourceComponent audioSource => AudioViewBuilder.BuildSource(audioSource),
            AudioListenerComponent => new AudioListenerView(),
            ScreenGuiComponent screenGui => new ScreenGuiView(
                screenGui.Enabled,
                screenGui.DisplayOrder,
                screenGui.ReferenceWidth,
                screenGui.ReferenceHeight),
            GuiElementComponent guiElement => new GuiElementView(
                guiElement.Kind.ToString(),
                guiElement.Anchor.ToString(),
                new[] { guiElement.Position.X, guiElement.Position.Y },
                new[] { guiElement.Size.X, guiElement.Size.Y },
                guiElement.Visible,
                guiElement.ZIndex,
                guiElement.BackgroundColor,
                guiElement.BackgroundOpacity,
                guiElement.BorderColor,
                guiElement.BorderThickness,
                guiElement.Text,
                guiElement.TextColor,
                guiElement.FontSize,
                guiElement.Progress,
                guiElement.FillColor),
            _ => throw new InvalidOperationException(
                "Component type " + component.GetType().Name + " has no scene view.")
        };
    }

    private static double[] ToArray(Vector3 vector)
    {
        return new[] { vector.X, vector.Y, vector.Z };
    }
}
