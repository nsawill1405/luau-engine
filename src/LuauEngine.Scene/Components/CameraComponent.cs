namespace LuauEngine.Scene;

public sealed class CameraComponent : EngineComponent
{
    public double FieldOfViewDegrees { get; set; } = 60.0;

    public double NearClip { get; set; } = 0.1;

    public double FarClip { get; set; } = 1000.0;

    public override EngineComponent Clone()
    {
        return new CameraComponent
        {
            FieldOfViewDegrees = FieldOfViewDegrees,
            NearClip = NearClip,
            FarClip = FarClip
        };
    }
}
