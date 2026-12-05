namespace LuauEngine.Mcp.Views;

public sealed record BoxColliderView(
    double[] Size,
    double[] Center,
    bool IsTrigger,
    int Layer,
    uint CollidesWith) : ComponentView;
