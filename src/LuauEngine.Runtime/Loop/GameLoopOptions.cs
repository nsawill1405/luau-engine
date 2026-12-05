namespace LuauEngine.Runtime;

// MaxStepsPerFrame caps catch-up after a long frame; extra time past the cap is dropped, not queued
public sealed record GameLoopOptions(
    double FixedDeltaSeconds = GameLoopOptions.DefaultFixedDeltaSeconds,
    int MaxStepsPerFrame = GameLoopOptions.DefaultMaxStepsPerFrame)
{
    public const double DefaultFixedDeltaSeconds = 1.0 / 60.0;
    public const int DefaultMaxStepsPerFrame = 5;

    public static GameLoopOptions Default { get; } = new();

    public void Validate()
    {
        bool isValidStep = double.IsFinite(FixedDeltaSeconds) && FixedDeltaSeconds > 0.0;
        if (!isValidStep)
        {
            throw new ArgumentOutOfRangeException(
                nameof(FixedDeltaSeconds),
                FixedDeltaSeconds,
                "Fixed delta must be positive and finite.");
        }

        if (MaxStepsPerFrame < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaxStepsPerFrame),
                MaxStepsPerFrame,
                "Max steps per frame must be at least 1.");
        }
    }
}
