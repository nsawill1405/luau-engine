namespace LuauEngine.Scene;

internal static class AudioComponentValidator
{
    public static void Validate(SceneDocument scene)
    {
        int listenerCount = 0;
        foreach (SceneObject sceneObject in scene.Objects)
        {
            foreach (EngineComponent component in sceneObject.Components)
            {
                if (component is AudioListenerComponent)
                {
                    listenerCount++;
                }

                if (component is AudioSourceComponent source)
                {
                    ValidateSource(sceneObject.Name, source);
                }
            }
        }

        if (listenerCount > 1)
        {
            throw new SceneSerializationException("A scene can have at most one audio listener.");
        }
    }

    private static void ValidateSource(string objectName, AudioSourceComponent source)
    {
        if (!double.IsFinite(source.Volume) || source.Volume < 0.0 || source.Volume > 4.0)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has audio volume {source.Volume}; it must be between 0 and 4.");
        }

        if (!double.IsFinite(source.Pitch) || source.Pitch <= 0.0 || source.Pitch > 4.0)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has audio pitch {source.Pitch}; " +
                "it must be greater than 0 and at most 4.");
        }

        if (!double.IsFinite(source.MinDistance) || source.MinDistance <= 0.0)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has audio minimum distance {source.MinDistance}; " +
                "it must be positive and finite.");
        }

        if (!double.IsFinite(source.MaxDistance) || source.MaxDistance < source.MinDistance)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has audio maximum distance {source.MaxDistance}; " +
                "it must be finite and at least its minimum distance.");
        }

        if (source.Priority < 0 || source.Priority > 255)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has audio priority {source.Priority}; it must be between 0 and 255.");
        }
    }
}
