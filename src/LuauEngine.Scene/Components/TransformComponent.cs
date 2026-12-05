namespace LuauEngine.Scene;

public sealed class TransformComponent : EngineComponent
{
    public Vector3 Position { get; set; } = Vector3.Zero;

    public Vector3 RotationDegrees { get; set; } = Vector3.Zero;

    public Vector3 Scale { get; set; } = Vector3.One;

    public override EngineComponent Clone()
    {
        return new TransformComponent
        {
            Position = Position,
            RotationDegrees = RotationDegrees,
            Scale = Scale
        };
    }
}
