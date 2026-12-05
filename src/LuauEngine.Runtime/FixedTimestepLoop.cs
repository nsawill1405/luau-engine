namespace LuauEngine.Runtime;

public sealed class FixedTimestepLoop
{
    private readonly double _fixedDeltaSeconds;
    private double _accumulatorSeconds;

    public FixedTimestepLoop(double fixedDeltaSeconds)
    {
        if (!double.IsFinite(fixedDeltaSeconds) || fixedDeltaSeconds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(fixedDeltaSeconds), "Fixed delta must be positive.");
        }

        _fixedDeltaSeconds = fixedDeltaSeconds;
    }

    public double FixedDeltaSeconds => _fixedDeltaSeconds;

    public double RemainingSeconds => _accumulatorSeconds;

    public int Advance(double frameSeconds, Action<double> step, int maximumSteps = 8)
    {
        if (!double.IsFinite(frameSeconds) || frameSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(frameSeconds), "Frame time must be zero or positive.");
        }

        ArgumentNullException.ThrowIfNull(step);

        _accumulatorSeconds += frameSeconds;
        var steps = 0;
        while (_accumulatorSeconds + 0.000000001 >= _fixedDeltaSeconds && steps < maximumSteps)
        {
            step(_fixedDeltaSeconds);
            _accumulatorSeconds -= _fixedDeltaSeconds;
            steps++;
        }

        if (steps == maximumSteps)
        {
            _accumulatorSeconds = 0;
        }

        return steps;
    }
}
