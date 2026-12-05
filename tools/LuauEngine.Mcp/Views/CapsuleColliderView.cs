namespace LuauEngine.Mcp.Views;

public sealed record CapsuleColliderView(
    double Radius,
    double Length,
    double[] Center,
    bool IsTrigger,
    int Layer,
    uint CollidesWith) : ComponentView;
