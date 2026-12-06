using System.Text.Json;
using System.Text.Json.Serialization;

namespace LuauEngine.Scene;

public static class SceneSerializer
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    public static string Serialize(SceneDocument scene)
    {
        SceneValidator.Validate(scene);

        var document = new SceneDocumentData
        {
            FormatVersion = SceneDocument.CurrentFormatVersion,
            Objects = scene.Objects.Select(SerializeObject).ToList()
        };
        return JsonSerializer.Serialize(document, Options);
    }

    public static SceneDocument Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);

        SceneDocumentData? document;
        try
        {
            document = JsonSerializer.Deserialize<SceneDocumentData>(json, Options);
        }
        catch (JsonException exception)
        {
            throw new SceneSerializationException($"Scene JSON is invalid: {exception.Message}");
        }

        if (document == null)
        {
            throw new SceneSerializationException("Scene JSON did not contain a document.");
        }

        if (document.FormatVersion != SceneDocument.CurrentFormatVersion)
        {
            throw new SceneSerializationException(
                $"Unsupported scene format version {document.FormatVersion}; " +
                $"expected {SceneDocument.CurrentFormatVersion}.");
        }

        if (document.Objects == null)
        {
            throw new SceneSerializationException("Scene document objects cannot be null.");
        }

        var scene = new SceneDocument();
        foreach (var objectData in document.Objects)
        {
            if (objectData.Id == Guid.Empty || objectData.ParentId == Guid.Empty)
            {
                throw new SceneSerializationException("Scene object IDs cannot be empty.");
            }

            if (string.IsNullOrWhiteSpace(objectData.Name))
            {
                throw new SceneSerializationException("Scene object names cannot be empty.");
            }

            if (objectData.Components == null)
            {
                throw new SceneSerializationException("Scene object components cannot be null.");
            }

            var sceneObject = new SceneObject(
                new SceneObjectId(objectData.Id),
                objectData.Name,
                objectData.ParentId == null ? null : new SceneObjectId(objectData.ParentId.Value));
            foreach (var componentData in objectData.Components)
            {
                sceneObject.AddSerializedComponent(DeserializeComponent(componentData));
            }

            scene.AddDeserializedObject(sceneObject);
        }

        SceneValidator.Validate(scene);
        return scene;
    }

    private static SceneObjectData SerializeObject(SceneObject sceneObject)
    {
        return new SceneObjectData
        {
            Id = sceneObject.Id.Value,
            ParentId = sceneObject.ParentId?.Value,
            Name = sceneObject.Name,
            Components = sceneObject.Components.Select(SerializeComponent).ToList()
        };
    }

    private static SceneComponentData SerializeComponent(EngineComponent component)
    {
        return component switch
        {
            TransformComponent transform => WriteComponent("transform", transform),
            CameraComponent camera => WriteComponent("camera", camera),
            PostProcessingComponent postProcessing => WriteComponent("postProcessing", postProcessing),
            LightComponent light => WriteComponent("light", light),
            ParticleEmitterComponent particleEmitter => WriteComponent("particleEmitter", particleEmitter),
            TilemapComponent tilemap => WriteComponent("tilemap", tilemap),
            SpriteAnimatorComponent spriteAnimator => WriteComponent("spriteAnimator", spriteAnimator),
            MeshRendererComponent meshRenderer => WriteComponent("meshRenderer", meshRenderer),
            SpriteRendererComponent spriteRenderer => WriteComponent("spriteRenderer", spriteRenderer),
            ScriptComponent script => WriteComponent("script", script),
            NetworkReplicationComponent replication => WriteComponent("networkReplication", replication),
            NetworkPlayerComponent networkPlayer => WriteComponent("networkPlayer", networkPlayer),
            RigidbodyComponent rigidbody => WriteComponent("rigidbody", rigidbody),
            BoxColliderComponent boxCollider => WriteComponent("boxCollider", boxCollider),
            SphereColliderComponent sphereCollider => WriteComponent("sphereCollider", sphereCollider),
            CapsuleColliderComponent capsuleCollider => WriteComponent("capsuleCollider", capsuleCollider),
            Rigidbody2DComponent rigidbody2D => WriteComponent("rigidbody2d", rigidbody2D),
            BoxCollider2DComponent boxCollider2D => WriteComponent("boxCollider2d", boxCollider2D),
            CircleCollider2DComponent circleCollider2D => WriteComponent("circleCollider2d", circleCollider2D),
            AudioSourceComponent audioSource => WriteComponent("audioSource", audioSource),
            AudioListenerComponent audioListener => WriteComponent("audioListener", audioListener),
            ScreenGuiComponent screenGui => WriteComponent("screenGui", screenGui),
            GuiElementComponent guiElement => WriteComponent("guiElement", guiElement),
            _ => throw new SceneSerializationException(
                $"Component type {component.GetType().Name} cannot be serialized.")
        };
    }

    private static SceneComponentData WriteComponent<T>(string type, T component)
    {
        return new SceneComponentData
        {
            Type = type,
            Version = 1,
            Data = JsonSerializer.SerializeToElement(component, Options)
        };
    }

    private static EngineComponent DeserializeComponent(SceneComponentData componentData)
    {
        if (string.IsNullOrWhiteSpace(componentData.Type))
        {
            throw new SceneSerializationException("Serialized component type cannot be empty.");
        }

        if (componentData.Version != 1)
        {
            throw new SceneSerializationException(
                $"Unsupported {componentData.Type} component version {componentData.Version}.");
        }

        if (componentData.Data.ValueKind != JsonValueKind.Object)
        {
            throw new SceneSerializationException(
                $"Serialized {componentData.Type} component data must be an object.");
        }

        return componentData.Type switch
        {
            "transform" => ReadComponent<TransformComponent>(componentData),
            "camera" => ReadComponent<CameraComponent>(componentData),
            "postProcessing" => ReadComponent<PostProcessingComponent>(componentData),
            "light" => ReadComponent<LightComponent>(componentData),
            "particleEmitter" => ReadComponent<ParticleEmitterComponent>(componentData),
            "tilemap" => ReadComponent<TilemapComponent>(componentData),
            "spriteAnimator" => ReadComponent<SpriteAnimatorComponent>(componentData),
            "meshRenderer" => ReadComponent<MeshRendererComponent>(componentData),
            "spriteRenderer" => ReadComponent<SpriteRendererComponent>(componentData),
            "script" => ReadComponent<ScriptComponent>(componentData),
            "networkReplication" => ReadComponent<NetworkReplicationComponent>(componentData),
            "networkPlayer" => ReadComponent<NetworkPlayerComponent>(componentData),
            "rigidbody" => ReadComponent<RigidbodyComponent>(componentData),
            "boxCollider" => ReadComponent<BoxColliderComponent>(componentData),
            "sphereCollider" => ReadComponent<SphereColliderComponent>(componentData),
            "capsuleCollider" => ReadComponent<CapsuleColliderComponent>(componentData),
            "rigidbody2d" => ReadComponent<Rigidbody2DComponent>(componentData),
            "boxCollider2d" => ReadComponent<BoxCollider2DComponent>(componentData),
            "circleCollider2d" => ReadComponent<CircleCollider2DComponent>(componentData),
            "audioSource" => ReadComponent<AudioSourceComponent>(componentData),
            "audioListener" => ReadComponent<AudioListenerComponent>(componentData),
            "screenGui" => ReadComponent<ScreenGuiComponent>(componentData),
            "guiElement" => ReadComponent<GuiElementComponent>(componentData),
            _ => throw new SceneSerializationException(
                $"Unknown scene component type '{componentData.Type}'.")
        };
    }

    private static EngineComponent ReadComponent<T>(SceneComponentData componentData) where T : EngineComponent
    {
        try
        {
            return componentData.Data.Deserialize<T>(Options)
                ?? throw new SceneSerializationException(
                    $"Serialized {componentData.Type} component data was empty.");
        }
        catch (JsonException exception)
        {
            throw new SceneSerializationException(
                $"Serialized {componentData.Type} component data is invalid: {exception.Message}");
        }
    }

    private static JsonSerializerOptions CreateOptions()
    {
        return new JsonSerializerOptions
        {
            AllowTrailingCommas = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            ReadCommentHandling = JsonCommentHandling.Disallow,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            WriteIndented = true,
            Converters =
            {
                new JsonStringEnumConverter(JsonNamingPolicy.CamelCase),
                new ScriptFieldValueJsonConverter()
            }
        };
    }

    private sealed class SceneDocumentData
    {
        public int FormatVersion { get; set; }

        public List<SceneObjectData> Objects { get; set; } = new();
    }

    private sealed class SceneObjectData
    {
        public Guid Id { get; set; }

        public Guid? ParentId { get; set; }

        public string Name { get; set; } = string.Empty;

        public List<SceneComponentData> Components { get; set; } = new();
    }

    private sealed class SceneComponentData
    {
        public string Type { get; set; } = string.Empty;

        public int Version { get; set; }

        public JsonElement Data { get; set; }
    }
}
