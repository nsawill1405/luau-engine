namespace LuauEngine.Scene;

public sealed class LightComponent : EngineComponent
{
    public LightKind Kind { get; set; } = LightKind.Directional;

    public string Color { get; set; } = "#FFFFFF";

    public double Intensity { get; set; } = 1.0;

    public override EngineComponent Clone()
    {
        return new LightComponent
        {
            Kind = Kind,
            Color = Color,
            Intensity = Intensity
        };
    }
}
