namespace LuauEngine.Scene;

public sealed class Rigidbody2DComponent : EngineComponent
{
    public RigidbodyType BodyType { get; set; } = RigidbodyType.Dynamic;

    public double Mass { get; set; } = 1.0;

    public double GravityScale { get; set; } = 1.0;

    public double LinearDamping { get; set; }

    public override EngineComponent Clone()
    {
        return new Rigidbody2DComponent
        {
            BodyType = BodyType,
            Mass = Mass,
            GravityScale = GravityScale,
            LinearDamping = LinearDamping
        };
    }
}
