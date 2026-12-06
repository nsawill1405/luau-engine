using System.Globalization;

namespace LuauEngine.Scene;

internal static class ParticleEmitterValidator
{
    public static void Validate(SceneObject sceneObject)
    {
        ParticleEmitterComponent? emitter = sceneObject.GetComponent<ParticleEmitterComponent>();
        if (emitter == null)
        {
            return;
        }

        ValidateFinite(sceneObject, emitter.EmissionRate, nameof(emitter.EmissionRate));
        ValidateFinite(sceneObject, emitter.Lifetime, nameof(emitter.Lifetime));
        ValidateFinite(sceneObject, emitter.Speed, nameof(emitter.Speed));
        ValidateFinite(sceneObject, emitter.SpreadDegrees, nameof(emitter.SpreadDegrees));
        ValidateFinite(sceneObject, emitter.StartSize, nameof(emitter.StartSize));
        ValidateFinite(sceneObject, emitter.EndSize, nameof(emitter.EndSize));
        ValidateFinite(sceneObject, emitter.Gravity, nameof(emitter.Gravity));

        if (emitter.EmissionRate < 0.0)
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has a negative particle emission rate.");
        }

        if (emitter.Lifetime <= 0.0)
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has a particle lifetime that is not positive.");
        }

        if (emitter.Speed < 0.0)
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has a negative particle speed.");
        }

        if (emitter.SpreadDegrees < 0.0 || emitter.SpreadDegrees > 180.0)
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has a particle spread outside 0..180 degrees.");
        }

        if (emitter.StartSize < 0.0 || emitter.EndSize < 0.0)
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has a negative particle size.");
        }

        if (emitter.MaxParticles < 1 || emitter.MaxParticles > 512)
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has a particle count outside 1..512.");
        }

        ValidateColor(sceneObject, emitter.StartColor, nameof(emitter.StartColor));
        ValidateColor(sceneObject, emitter.EndColor, nameof(emitter.EndColor));
    }

    private static void ValidateFinite(SceneObject sceneObject, double value, string propertyName)
    {
        if (!double.IsFinite(value))
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has {propertyName} {value}, which is not finite.");
        }
    }

    private static void ValidateColor(SceneObject sceneObject, string color, string propertyName)
    {
        bool valid = color is not null && color.Length == 7 && color[0] == '#';
        if (valid)
        {
            valid = int.TryParse(
                color.AsSpan(1),
                NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture,
                out _);
        }

        if (!valid)
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' has {propertyName} '{color}', which is not a #RRGGBB color.");
        }
    }
}
