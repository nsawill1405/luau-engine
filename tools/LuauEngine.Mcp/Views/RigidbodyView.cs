namespace LuauEngine.Mcp.Views;

public sealed record RigidbodyView(
    string BodyType,
    double Mass,
    double LinearDamping,
    double AngularDamping,
    bool UseGravity,
    bool FreezeRotation) : ComponentView;
