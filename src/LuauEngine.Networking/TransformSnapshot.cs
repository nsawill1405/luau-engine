namespace LuauEngine.Networking;

public sealed record TransformSnapshot(
    uint Tick,
    uint LastProcessedInputSequence,
    IReadOnlyList<TransformSnapshotEntry> Entries);
