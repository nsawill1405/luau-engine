namespace LuauEngine.Scene;

public sealed class ParticleEmitterComponent : EngineComponent
{
    public bool Enabled { get; set; } = true;

    public double EmissionRate { get; set; } = 20.0;

    public double Lifetime { get; set; } = 1.2;

    public double Speed { get; set; } = 3.0;

    public double SpreadDegrees { get; set; } = 25.0;

    public double StartSize { get; set; } = 0.25;

    public double EndSize { get; set; } = 0.05;

    public string StartColor { get; set; } = "#FFE066";

    public string EndColor { get; set; } = "#FF5500";

    public double Gravity { get; set; } = -2.0;

    public int MaxParticles { get; set; } = 64;

    public override EngineComponent Clone()
    {
        return new ParticleEmitterComponent
        {
            Enabled = Enabled,
            EmissionRate = EmissionRate,
            Lifetime = Lifetime,
            Speed = Speed,
            SpreadDegrees = SpreadDegrees,
            StartSize = StartSize,
            EndSize = EndSize,
            StartColor = StartColor,
            EndColor = EndColor,
            Gravity = Gravity,
            MaxParticles = MaxParticles
        };
    }
}
