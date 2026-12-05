namespace LuauEngine.Networking;

public sealed record SnapshotStats(
    uint Tick,
    bool IsKeyframe,
    int EntityCount,
    int PacketCount,
    int ByteCount);
