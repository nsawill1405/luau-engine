namespace LuauEngine.Mcp.Views;

public sealed record Rigidbody2DView(
    string BodyType,
    double Mass,
    double GravityScale,
    double LinearDamping) : ComponentView;
