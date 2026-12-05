namespace LuauEngine.Mcp.Views;

public sealed record AudioSourceView(
    string ClipAssetId,
    double Volume,
    double Pitch,
    bool Loop,
    bool PlayOnStart,
    bool Spatial,
    double MinDistance,
    double MaxDistance,
    int Priority) : ComponentView;
