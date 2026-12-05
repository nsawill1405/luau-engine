namespace LuauEngine.Scene;

public sealed class RigidbodyComponent : EngineComponent
{
    public RigidbodyType BodyType { get; set; } = RigidbodyType.Dynamic;

    public double Mass { get; set; } = 1.0;

    public double LinearDamping { get; set; } = 0.03;

    public double AngularDamping { get; set; } = 0.03;

    public bool UseGravity { get; set; } = true;

    // dynamic bodies only: contacts and impulses never rotate the body; optional in scene files
    public bool FreezeRotation { get; set; }

    public override EngineComponent Clone()
    {
        return new RigidbodyComponent
        {
            BodyType = BodyType,
            Mass = Mass,
            LinearDamping = LinearDamping,
            AngularDamping = AngularDamping,
            UseGravity = UseGravity,
            FreezeRotation = FreezeRotation
        };
    }
}
