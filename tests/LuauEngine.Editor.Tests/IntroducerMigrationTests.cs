using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class IntroducerMigrationTests
{
    private const string Loopback = "127.0.0.1";

    [Fact]
    public void IntroducerSessionMigratesThroughTheSameRoom()
    {
        var joinCode = JoinCode.Generate();
        var migrationPorts = TestPorts.ReserveUdpPorts(2);
        var scene = CreateScene();
        using var introducer = new NatIntroducer();
        using var host = new NetworkHost(CreateSettings(joinCode, null));
        var replicationHost = new TransformReplicationHost(host, MigrationTestSession.CreateAvatarRegistry());
        using var successor = new MigrationTestMember(scene, CreateSettings(joinCode, migrationPorts[0]));
        using var member = new MigrationTestMember(scene, CreateSettings(joinCode, migrationPorts[1]));
        var members = new[] { successor, member };
        var hostWorld = SceneWorldFactory.CreateWorld(scene);
        introducer.Start(0);
        var introducerPort = introducer.Port;
        replicationHost.BindScene(hostWorld);
        host.Start(0, MigrationTestSession.SessionKey, TransformReplicationMessages.ProtocolVersion);
        host.RegisterWithIntroducer(Loopback, introducerPort);
        Pump(introducer, host, members, () => introducer.RegisteredRoomCount == 1);

        foreach (var joining in members)
        {
            joining.Client.ConnectThroughIntroducer(
                Loopback,
                introducerPort,
                MigrationTestSession.SessionKey,
                TransformReplicationMessages.ProtocolVersion);
            Pump(introducer, host, members, () => joining.Replication.IsSessionReady);
        }

        var memberPeerId = member.Replication.LocalPeerId!.Value;
        var memberEntity = replicationHost.Spawn("avatar", Vector3.Zero, Vector3.Zero, memberPeerId);
        var memberNetworkId = hostWorld.GetComponent<NetworkIdentityComponent>(memberEntity).NetworkId.Value;
        Pump(introducer, host, members, () => member.Replication.OwnedNetworkId == memberNetworkId);
        var plan = member.Replication.MigrationPlan!;
        var introducerEndpoint = NetworkEndpoint.Introducer(Loopback, introducerPort);
        Assert.All(plan.Successors, entry => Assert.Equal(introducerEndpoint, entry.Endpoint));

        replicationHost.LeaveWithMigration();
        var migrationTimeout = TimeSpan.FromSeconds(12);
        Pump(introducer, null, members, () => members.All(entry => entry.CompletedAs != null), migrationTimeout);
        var newHost = (NetworkHost)successor.Migrator.Host!;
        Pump(introducer, null, members, () => member.Replication.OwnedNetworkId == memberNetworkId);

        Assert.Equal(true, successor.CompletedAs);
        Assert.Equal(false, member.CompletedAs);
        Assert.True(newHost.IsRegisteredWithIntroducer);
        Assert.Equal(member.Client.MemberToken, newHost.GetMember(newHost.PeerIds.Single())!.MemberToken);
        Assert.True(introducer.IntroductionCount >= 3);
    }

    private static NetworkSettings CreateSettings(JoinCode joinCode, int? migrationPort)
    {
        return new NetworkSettings(
            DisconnectTimeoutMs: 1000,
            PingIntervalMs: 200,
            ReconnectDelayMs: 100,
            IntroductionTimeoutMs: 2000,
            JoinCode: joinCode,
            MigrationListenPort: migrationPort,
            MigrationCandidateTimeoutMs: 2500);
    }

    private static void Pump(
        NatIntroducer introducer,
        NetworkHost? host,
        IReadOnlyList<MigrationTestMember> members,
        Func<bool> completed)
    {
        Pump(introducer, host, members, completed, TimeSpan.FromSeconds(4));
    }

    private static void Pump(
        NatIntroducer introducer,
        NetworkHost? host,
        IReadOnlyList<MigrationTestMember> members,
        Func<bool> completed,
        TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow.Add(timeout);
        while (!completed() && DateTime.UtcNow < deadline)
        {
            introducer.Poll();
            host?.Poll();
            foreach (var member in members)
            {
                member.Migrator.Poll();
            }

            Thread.Sleep(5);
        }

        Assert.True(completed(), "Timed out waiting for the introducer migration.");
    }

    private static SceneDocument CreateScene()
    {
        var scene = new SceneDocument();
        var crate = scene.CreateObject("Crate");
        crate.AddComponent(new TransformComponent());
        crate.AddComponent(new NetworkReplicationComponent());
        return scene;
    }
}
