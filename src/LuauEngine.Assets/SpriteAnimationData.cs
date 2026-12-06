namespace LuauEngine.Assets;

public sealed record SpriteAnimationData(
    AssetId? Texture,
    int FrameWidth,
    int FrameHeight,
    int Spacing,
    int Margin,
    IReadOnlyList<SpriteAnimationClipData> Clips,
    IReadOnlyList<SpriteAnimationStateData> States,
    IReadOnlyList<SpriteAnimationTransitionData> Transitions)
{
    public SpriteAnimationData(
        AssetId? texture,
        int frameWidth,
        int frameHeight,
        int spacing,
        int margin,
        IReadOnlyList<SpriteAnimationClipData> clips)
        : this(texture, frameWidth, frameHeight, spacing, margin, clips, [], [])
    {
    }
}

public sealed record SpriteAnimationClipData(
    string Name,
    IReadOnlyList<int> Frames,
    double FramesPerSecond,
    bool Loop);

public sealed record SpriteAnimationStateData(
    string Name,
    string Clip,
    double Speed);

public enum SpriteAnimationTransitionCondition
{
    Greater,
    Less,
    Equal,
    NotEqual
}

public sealed record SpriteAnimationTransitionData(
    string From,
    string To,
    string Parameter,
    SpriteAnimationTransitionCondition Condition,
    double Value);
