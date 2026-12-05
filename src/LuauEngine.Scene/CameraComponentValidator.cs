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

        bool isFieldOfViewValid = double.IsFinite(camera.FieldOfViewDegrees) &&
            camera.FieldOfViewDegrees > 0.0 &&
            camera.FieldOfViewDegrees < 180.0;
        if (!isFieldOfViewValid)
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has camera field of view {camera.FieldOfViewDegrees}; " +
                "it must be between 0 and 180 degrees.");
        }

        bool isNearPositive = double.IsFinite(camera.NearClip) && camera.NearClip > 0.0;
        if (!isNearPositive)
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has camera near clip {camera.NearClip}; " +
                "it must be positive and finite.");
        }

        bool isFarBeyondNear = double.IsFinite(camera.FarClip) && camera.FarClip > camera.NearClip;
        if (!isFarBeyondNear)
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has camera far clip {camera.FarClip}; " +
                "it must be finite and greater than the near clip.");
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
