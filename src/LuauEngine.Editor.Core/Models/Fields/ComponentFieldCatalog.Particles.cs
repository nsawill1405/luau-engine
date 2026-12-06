using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.Models;

public static partial class ComponentFieldCatalog
{
    private static List<ComponentField> ParticleEmitterFields(ParticleEmitterComponent emitter)
    {
        return new List<ComponentField>
        {
            ComponentField.Boolean(
                nameof(ParticleEmitterComponent.Enabled),
                "Enabled",
                () => emitter.Enabled,
                value => emitter.Enabled = value),
            ComponentField.Number(
                nameof(ParticleEmitterComponent.EmissionRate),
                "Emission rate",
                () => emitter.EmissionRate,
                value => emitter.EmissionRate = value,
                minimum: 0.0),
            ComponentField.Number(
                nameof(ParticleEmitterComponent.Lifetime),
                "Lifetime",
                () => emitter.Lifetime,
                value => emitter.Lifetime = value,
                minimum: 0.0),
            ComponentField.Number(
                nameof(ParticleEmitterComponent.Speed),
                "Speed",
                () => emitter.Speed,
                value => emitter.Speed = value,
                minimum: 0.0),
            ComponentField.Number(
                nameof(ParticleEmitterComponent.SpreadDegrees),
                "Spread (deg)",
                () => emitter.SpreadDegrees,
                value => emitter.SpreadDegrees = value,
                minimum: 0.0,
                maximum: 180.0),
            ComponentField.Number(
                nameof(ParticleEmitterComponent.StartSize),
                "Start size",
                () => emitter.StartSize,
                value => emitter.StartSize = value,
                minimum: 0.0),
            ComponentField.Number(
                nameof(ParticleEmitterComponent.EndSize),
                "End size",
                () => emitter.EndSize,
                value => emitter.EndSize = value,
                minimum: 0.0),
            ComponentField.Color(
                nameof(ParticleEmitterComponent.StartColor),
                "Start color",
                () => emitter.StartColor,
                value => emitter.StartColor = value),
            ComponentField.Color(
                nameof(ParticleEmitterComponent.EndColor),
                "End color",
                () => emitter.EndColor,
                value => emitter.EndColor = value),
            ComponentField.Number(
                nameof(ParticleEmitterComponent.Gravity),
                "Gravity",
                () => emitter.Gravity,
                value => emitter.Gravity = value),
            ComponentField.Integer(
                nameof(ParticleEmitterComponent.MaxParticles),
                "Max particles",
                () => emitter.MaxParticles,
                value => emitter.MaxParticles = (int)value,
                minimum: 1,
                maximum: 512)
        };
    }
}
