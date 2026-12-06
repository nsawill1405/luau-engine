namespace LuauEngine.Mcp.Views;

public sealed record ParticleEmitterView(
    bool Enabled,
    double EmissionRate,
    double Lifetime,
    double Speed,
    double SpreadDegrees,
    double StartSize,
    double EndSize,
    string StartColor,
    string EndColor,
    double Gravity,
    int MaxParticles) : ComponentView;
