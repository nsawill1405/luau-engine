namespace LuauEngine.Networking;

public sealed record SnapshotSettings(
    int TicksPerSnapshot = 3,
    int SnapshotsPerKeyframe = 20,
    int RedundantSnapshots = 3)
{
    public int TicksPerSnapshot { get; init; } = RequireAtLeastOne(
        TicksPerSnapshot,
        nameof(TicksPerSnapshot));

    public int SnapshotsPerKeyframe { get; init; } = RequireAtLeastOne(
        SnapshotsPerKeyframe,
        nameof(SnapshotsPerKeyframe));

    public int RedundantSnapshots { get; init; } = RequireAtLeastOne(
        RedundantSnapshots,
        nameof(RedundantSnapshots));

    private static int RequireAtLeastOne(int value, string propertyName)
    {
        if (value < 1)
        {
            throw new ArgumentOutOfRangeException(propertyName);
        }

        return value;
    }
}
