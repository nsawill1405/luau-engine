using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SnapshotRateTests
{
    private const int SnapshotRatePort = 38129;

    [Fact]
    public void SendSnapshotIfDueSendsFirstSnapshotAndWaitsForInterval()
    {
        var hostWorld = SceneWorldFactory.CreateWorld(new SceneDocument());
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationHost = new TransformReplicationHost(
            host,
            new NetworkSpawnRegistry(),
            new SnapshotSettings(TicksPerSnapshot: 3, SnapshotsPerKeyframe: 20));
        replicationHost.BindScene(hostWorld);
        host.Start(
            SnapshotRatePort,
            "snapshot-rate-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            SnapshotRatePort,
            "snapshot-rate-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => client.IsConnected && host.PeerIds.Count == 1);

        Assert.True(replicationHost.SendSnapshotIfDue(hostWorld, 10));
        Assert.False(replicationHost.SendSnapshotIfDue(hostWorld, 11));
        Assert.False(replicationHost.SendSnapshotIfDue(hostWorld, 12));
        Assert.True(replicationHost.SendSnapshotIfDue(hostWorld, 13));
        Assert.Equal((uint)13, replicationHost.LastSnapshotStats.Tick);
    }

    [Fact]
    public void SnapshotSettingsRejectValuesBelowOne()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SnapshotSettings(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SnapshotSettings(1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SnapshotSettings(1, 1, 0));
    }
}
