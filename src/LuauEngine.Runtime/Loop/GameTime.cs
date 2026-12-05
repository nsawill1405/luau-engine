namespace LuauEngine.Runtime;

// FrameNumber and FixedStepNumber count from 1; both are 0 before the first Tick.
// TotalSeconds is the sum of every frame time handed to Tick, including the current one.
public readonly record struct GameTime(
    double TotalSeconds,
    double DeltaSeconds,
    double FixedDeltaSeconds,
    long FrameNumber,
    long FixedStepNumber);
