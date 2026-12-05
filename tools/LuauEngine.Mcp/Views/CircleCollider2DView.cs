namespace LuauEngine.Mcp.Views;

public sealed record CircleCollider2DView(
    double Radius,
    double[] Offset,
    bool IsTrigger,
    int Layer,
    uint CollidesWith,
    double Friction,
    double Bounciness) : ComponentView;
