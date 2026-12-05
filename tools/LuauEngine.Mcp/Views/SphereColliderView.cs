namespace LuauEngine.Mcp.Views;

public sealed record SphereColliderView(
    double Radius,
    double[] Center,
    bool IsTrigger,
    int Layer,
    uint CollidesWith) : ComponentView;
