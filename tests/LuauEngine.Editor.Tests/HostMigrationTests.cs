using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class HostMigrationTests
{
    [Fact]
    public void LeavingHostHandsTheSessionToTheFirstEligibleClient()
    {
        using var session = new MigrationTestSession(38610, 38611, 38612, null);
        session.StartWithAvatars();
        var before = CaptureSession(session);

        session.ReplicationHost.LeaveWithMigration();
        session.PumpUntilMigrated(member => member.CompletedAs != null);

        AssertMigratedTo(session, before, newHostIndex: 0);
        AssertSnapshotsFlow(session, newHostIndex: 0);
    }

    [Fact]
    public void TimedOutHostIsReplacedByTheFirstEligibleClient()
    {
        using var session = new MigrationTestSession(38620, 38621, 38622, null);
        session.StartWithAvatars();
        var before = CaptureSession(session);

        session.Host.StopWithoutNotifyingPeers();
        session.PumpUntilMigrated(member => member.CompletedAs != null);

        Assert.All(
            session.Members,
            member => Assert.Equal(NetworkDisconnectReason.Timeout, member.FirstDisconnectReason));
        AssertMigratedTo(session, before, newHostIndex: 0);
        AssertSnapshotsFlow(session, newHostIndex: 0);
    }

    [Fact]
    public void SecondSuccessorTakesOverWhenTheFirstIsUnreachable()
    {
        using var session = new MigrationTestSession(38630, 38631, 38632, null);
        session.StartWithAvatars();
        var unreachable = session.Members[0];
        var unreachableNetworkId = unreachable.Replication.OwnedNetworkId!.Value;

        session.Host.StopWithoutNotifyingPeers();
        unreachable.IsLive = false;
        unreachable.Client.Stop();
        session.PumpUntilMigrated(member => member.CompletedAs != null);

        var newHost = session.Members[1];
        var remaining = session.Members[2];
        Assert.Equal(true, newHost.CompletedAs);
        Assert.Equal(false, remaining.CompletedAs);
        Assert.Equal(HostMigrationPhase.Host, newHost.Migrator.Phase);
        Assert.Equal(1, newHost.Migrator.ReplicationHost!.PendingMemberCount);
        Assert.Null(remaining.GetIdentity(unreachableNetworkId).OwnerPeerId);
        Assert.Equal(0, unreachable.StartedCount);

        // the unreachable member never comes back so its reservation lapses after the reconnect window
        session.PumpUntil(
            () => newHost.Migrator.ReplicationHost.PendingMemberCount == 0,
            MigrationTestSession.MigrationTimeout);
        Assert.Null(newHost.GetIdentity(unreachableNetworkId).OwnerPeerId);
    }

    [Fact]
    public void MigrationFailsWhenNoClientCanHost()
    {
        using var session = new MigrationTestSession(38640, null, null);
        session.StartWithAvatars();

        session.ReplicationHost.LeaveWithMigration();
        session.PumpUntilMigrated(member => member.FailedCount == 1);

        Assert.All(session.Members, member =>
        {
            Assert.Equal(1, member.StartedCount);
            Assert.Null(member.CompletedAs);
            Assert.Equal(HostMigrationPhase.Client, member.Migrator.Phase);
            Assert.Equal(NetworkDisconnectReason.MigrationFailed, member.Client.LastDisconnectReason);
            Assert.Equal(member.SpawnedCount, member.DestroyedCount);
            Assert.Null(member.Replication.MigrationPlan);
        });
    }

    [Fact]
    public void DeliberateShutdownDoesNotMigrate()
    {
        using var session = new MigrationTestSession(38650, 38651, null);
        session.StartWithAvatars();

        session.Host.Stop();
        session.PumpUntil(() => session.Members.All(member => member.Client.LastDisconnectReason != null));
        session.PumpFor(TimeSpan.FromMilliseconds(200));

        Assert.All(session.Members, member =>
        {
            Assert.Equal(NetworkDisconnectReason.HostShutdown, member.Client.LastDisconnectReason);
            Assert.Equal(0, member.StartedCount);
            Assert.Equal(HostMigrationPhase.Client, member.Migrator.Phase);
            Assert.Equal(member.SpawnedCount, member.DestroyedCount);
        });
    }

    private static SessionCapture CaptureSession(MigrationTestSession session)
    {
        var entities = session.Members.Select(member => member.CaptureNetworkEntities()).ToList();
        var owned = session.Members.Select(member => member.Replication.OwnedNetworkId!.Value).ToList();
        var spawned = session.Members.Select(member => member.SpawnedCount).ToList();
        var sessionId = session.ReplicationHost.SessionId;
        return new SessionCapture(entities, owned, spawned, sessionId);
    }

    private static void AssertMigratedTo(MigrationTestSession session, SessionCapture before, int newHostIndex)
    {
        var newHost = session.Members[newHostIndex];
        var replicationHost = newHost.Migrator.ReplicationHost!;
        var clients = session.Members.Where(member => member != newHost).ToList();
        session.PumpUntil(() => clients.All(member =>
            member.Replication.MigrationPlan?.Members.Count == clients.Count &&
            member.Replication.OwnedNetworkId != null));

        Assert.Equal(true, newHost.CompletedAs);
        Assert.Equal(HostMigrationPhase.Host, newHost.Migrator.Phase);
        Assert.Equal(before.SessionId, replicationHost.SessionId);
        Assert.Equal(new[] { before.OwnedNetworkIds[newHostIndex] }, replicationHost.HostNetworkIds);
        Assert.Equal(0, replicationHost.PendingMemberCount);
        Assert.Equal(clients.Count, newHost.Migrator.Host!.PeerIds.Count);
        foreach (var (member, index) in session.Members.Select((member, index) => (member, index)))
        {
            // same network ids on the same local entities with nothing respawned or destroyed
            Assert.Equal(before.Entities[index], member.CaptureNetworkEntities());
            Assert.Equal(before.SpawnedCounts[index], member.SpawnedCount);
            Assert.Equal(0, member.DestroyedCount);
            Assert.DoesNotContain(
                member.World.Query<SceneObjectReferenceComponent>(),
                entry => entry.Component.SceneObjectId == session.BarrelId);
            Assert.Equal(1, member.StartedCount);
            Assert.Equal(0, member.FailedCount);
            if (member == newHost)
            {
                continue;
            }

            Assert.Equal(false, member.CompletedAs);
            Assert.Equal(before.OwnedNetworkIds[index], member.Replication.OwnedNetworkId);
            Assert.Null(member.GetIdentity(before.OwnedNetworkIds[newHostIndex]).OwnerPeerId);
            Assert.Equal(before.SessionId, member.Replication.MigrationPlan!.SessionId);
            Assert.Equal(before.Entities[index].Keys.Max() + 1, member.Replication.MigrationPlan.NextNetworkId);
        }
    }

    private static void AssertSnapshotsFlow(MigrationTestSession session, int newHostIndex)
    {
        var newHost = session.Members[newHostIndex];
        var hostNetworkId = newHost.Migrator.ReplicationHost!.HostNetworkIds.Single();
        var hostEntity = newHost.CaptureNetworkEntities()[hostNetworkId];
        newHost.World.GetComponent<TransformComponent>(hostEntity).Position = new Vector3(5.0, 0.0, 0.0);
        var clients = session.Members.Where(member => member != newHost).ToList();

        newHost.Migrator.ReplicationHost.SendSnapshot(newHost.World, 1);
        session.PumpUntil(() => clients.All(member => member.Replication.LatestTick == 1));

        Assert.All(clients, member =>
        {
            var entity = member.CaptureNetworkEntities()[hostNetworkId];
            Assert.Equal(5.0, member.World.GetComponent<TransformComponent>(entity).Position.X, precision: 5);
        });
    }

    private sealed record SessionCapture(
        IReadOnlyList<Dictionary<uint, Entity>> Entities,
        IReadOnlyList<uint> OwnedNetworkIds,
        IReadOnlyList<int> SpawnedCounts,
        Guid SessionId);
}
