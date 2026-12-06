namespace LuauEngine.Scene;

internal static class LightComponentValidator
{
    public static void Validate(SceneObject sceneObject)
    {
        LightComponent? light = sceneObject.GetComponent<LightComponent>();
        if (light == null)
        {
            return;
        }

        ValidateAngle(sceneObject, light.InnerConeAngleDegrees, nameof(light.InnerConeAngleDegrees));
        ValidateAngle(sceneObject, light.OuterConeAngleDegrees, nameof(light.OuterConeAngleDegrees));

        if (light.InnerConeAngleDegrees > light.OuterConeAngleDegrees)
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has an inner cone angle larger than its outer cone angle.");
        }
    }

    private static void ValidateAngle(SceneObject sceneObject, double angleDegrees, string propertyName)
    {
        if (!double.IsFinite(angleDegrees) || angleDegrees <= 0.0 || angleDegrees >= 90.0)
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has {propertyName} {angleDegrees}, " +
                "which is not a finite angle in degrees between 0 and 90.");
        }
    }
}
