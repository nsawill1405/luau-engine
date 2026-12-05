namespace LuauEngine.Scene;

internal static class CameraComponentValidator
{
    public static void Validate(SceneObject sceneObject)
    {
        CameraComponent? camera = sceneObject.GetComponent<CameraComponent>();
        if (camera == null)
        {
            return;
        }

        if (!Enum.IsDefined(camera.Projection))
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has camera projection {camera.Projection}, " +
                "which is not supported.");
        }

        bool isSizePositive = double.IsFinite(camera.OrthographicSize) && camera.OrthographicSize > 0.0;
        if (!isSizePositive)
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has camera orthographic size {camera.OrthographicSize}; " +
                "it must be positive and finite.");
        }
    }
}
