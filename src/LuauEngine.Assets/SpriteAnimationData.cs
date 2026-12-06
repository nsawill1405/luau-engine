namespace LuauEngine.Assets;

public sealed record SpriteAnimationData(
    AssetId? Texture,
    int FrameWidth,
    int FrameHeight,
    int Spacing,
    int Margin,
    IReadOnlyList<SpriteAnimationClipData> Clips);

public sealed record SpriteAnimationClipData(
    string Name,
    IReadOnlyList<int> Frames,
    double FramesPerSecond,
    bool Loop);
