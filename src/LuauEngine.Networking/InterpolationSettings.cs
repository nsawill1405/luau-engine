namespace LuauEngine.Networking;

public sealed record InterpolationSettings(int DelayTicks = 6, int MaxSamplesPerEntity = 32)
{
    public int DelayTicks { get; init; } = RequireAtLeastOne(
        DelayTicks,
        nameof(DelayTicks));

    public int MaxSamplesPerEntity { get; init; } = RequireAtLeast(
        MaxSamplesPerEntity,
        2,
        nameof(MaxSamplesPerEntity));

    private static int RequireAtLeastOne(int value, string propertyName)
    {
        return RequireAtLeast(value, 1, propertyName);
    }

    private static int RequireAtLeast(int value, int minimum, string propertyName)
    {
        if (value < minimum)
        {
            throw new ArgumentOutOfRangeException(propertyName);
        }

        return value;
    }
}
