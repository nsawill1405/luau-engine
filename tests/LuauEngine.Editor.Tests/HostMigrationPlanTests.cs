using LuauEngine.Networking;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class HostMigrationPlanTests
{
    private static readonly IEqualityComparer<MigrationPlan?> PlanComparer = new MigrationPlanComparer();

    [Fact]
    public void PlanFollowsJoinsAndLeavesInJoinOrder()
    {
        using var session = new MigrationTestSession(true, false, true);
        session.StartWithAvatars();
        var first = session.Members[0];
        var plan = first.Replication.MigrationPlan!;

        Assert.Equal(
            session.Members.Select(member => member.Client.MemberToken),
            plan.Members.Select(member => member.MemberToken));
        Assert.Equal(
            session.Members.Select(member => member.Replication.LocalPeerId!.Value),
            plan.Members.Select(member => member.PeerId));
        int?[] expectedPorts = { session.MigrationPorts[0], null, session.MigrationPorts[2] };
        int[] expectedSuccessorPorts = { session.MigrationPorts[0]!.Value, session.MigrationPorts[2]!.Value };
        Assert.Equal(expectedPorts, plan.Members.Select(member => member.Endpoint?.Port));
        Assert.Equal(expectedSuccessorPorts, plan.Successors.Select(member => member.Endpoint!.Port));
        Assert.All(plan.Successors, member =>
            Assert.Equal(NetworkEndpoint.Direct("127.0.0.1", member.Endpoint!.Port), member.Endpoint));
        Assert.Equal(session.ReplicationHost.SessionId, plan.SessionId);

        // the plan was last sent when the third member joined, before the four avatars spawned
        Assert.Equal(3u, plan.NextNetworkId);
        Assert.All(session.Members, member => Assert.Equal(plan, member.Replication.MigrationPlan, PlanComparer));

        var leaving = session.Members[2];
        leaving.IsLive = false;
        leaving.Client.Stop();
        session.PumpUntil(() => first.Replication.MigrationPlan!.Members.Count == 2);

        var updatedPlan = first.Replication.MigrationPlan!;
        Assert.True(updatedPlan.Generation > plan.Generation);
        Assert.Equal(
            session.Members.Take(2).Select(member => member.Client.MemberToken),
            updatedPlan.Members.Select(member => member.MemberToken));
        Assert.Single(updatedPlan.Successors);
        Assert.Null(leaving.Replication.MigrationPlan);
    }

    [Fact]
    public void MemberTokenAndPortReachTheHost()
    {
        using var session = new MigrationTestSession(true);
        var member = session.Members[0];
        var protocolVersion = TransformReplicationMessages.ProtocolVersion;
        session.ReplicationHost.BindScene(session.HostWorld);
        session.Host.Start(0, MigrationTestSession.SessionKey, protocolVersion);
        session.ConnectMember(member);
        var firstToken = member.Client.MemberToken;

        var hostMember = session.Host.GetMember(session.Host.PeerIds.Single())!;
        Assert.NotEqual(Guid.Empty, firstToken);
        Assert.Equal(firstToken, hostMember.MemberToken);
        var expectedEndpoint = NetworkEndpoint.Direct("127.0.0.1", session.MigrationPorts[0]!.Value);
        Assert.Equal(expectedEndpoint, hostMember.MigrationEndpoint);

        // a fresh connect is a fresh membership so it gets a new token
        member.Client.Stop();
        session.PumpUntil(() => session.Host.PeerIds.Count == 0);
        session.ConnectMember(member);
        Assert.NotEqual(firstToken, member.Client.MemberToken);
        Assert.Equal(member.Client.MemberToken, session.Host.GetMember(session.Host.PeerIds.Single())!.MemberToken);
    }

    [Fact]
    public void MigrationMessagesRoundTrip()
    {
        var members = new[]
        {
            new MigrationMember(Guid.NewGuid(), 3, NetworkEndpoint.Direct("10.0.0.7", 40000)),
            new MigrationMember(Guid.NewGuid(), 0, null)
        };
        var plan = new MigrationPlan(Guid.NewGuid(), 9, 42, members);

        var payload = MigrationMessages.WriteMigrationPlan(plan);
        var roundTripped = MigrationMessages.ReadMigrationPlan(payload);

        Assert.Equal(MigrationMessages.MigrationPlanType, payload[0]);
        Assert.Equal(plan, roundTripped, PlanComparer);
        Assert.Equal(members[0], roundTripped.Successors.Single());
        var hostLeaving = MigrationMessages.WriteHostLeaving();
        var expectedHostLeaving = new[]
        {
            MigrationMessages.HostLeavingType,
            TransformReplicationMessages.ProtocolVersion
        };
        Assert.Equal(expectedHostLeaving, hostLeaving);
        MigrationMessages.ReadHostLeaving(hostLeaving);
        Assert.Throws<NetworkReplicationException>(() => MigrationMessages.ReadMigrationPlan(payload[..^3]));
    }

    [Fact]
    public void MigrationSettingsAreValidated()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new NetworkSettings(MigrationListenPort: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NetworkSettings(MigrationListenPort: 70000));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NetworkSettings(MigrationCandidateTimeoutMs: 0));
        Assert.True(new NetworkSettings(MigrationListenPort: 38600).CanBecomeHost);
        Assert.False(new NetworkSettings().CanBecomeHost);
    }

    private sealed class MigrationPlanComparer : IEqualityComparer<MigrationPlan?>
    {
        public bool Equals(MigrationPlan? left, MigrationPlan? right)
        {
            if (left == null || right == null)
            {
                return left == right;
            }

            return left.SessionId == right.SessionId &&
                left.Generation == right.Generation &&
                left.NextNetworkId == right.NextNetworkId &&
                left.Members.SequenceEqual(right.Members);
        }

        public int GetHashCode(MigrationPlan? plan)
        {
            return plan?.SessionId.GetHashCode() ?? 0;
        }
    }
}
