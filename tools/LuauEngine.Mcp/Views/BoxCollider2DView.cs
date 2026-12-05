namespace LuauEngine.Mcp.Views;

public sealed record BoxCollider2DView(
    double[] Size,
    double[] Offset,
    bool IsTrigger,
    int Layer,
    uint CollidesWith,
    double Friction,
    double Bounciness) : ComponentView;
