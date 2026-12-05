namespace LuauEngine.Mcp.Views;

public sealed record CameraView(double FieldOfViewDegrees, double NearClip, double FarClip) : ComponentView;
