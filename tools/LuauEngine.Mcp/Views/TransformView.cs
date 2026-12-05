namespace LuauEngine.Mcp.Views;

public sealed record TransformView(double[] Position, double[] RotationDegrees, double[] Scale) : ComponentView;
