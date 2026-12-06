namespace LuauEngine.Mcp.Views;

public sealed record SpriteAnimatorView(
    string AnimationAssetId,
    string InitialClip,
    bool AutoPlay,
    double Speed,
    int SortingOrder) : ComponentView;
