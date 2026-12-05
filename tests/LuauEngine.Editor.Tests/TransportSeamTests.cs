using LuauEngine.Networking;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class TransportSeamTests
{
    private const string SessionKey = "transport-seam-test";

    [Fact]
    public void LiteNetLibTransportsImplementTheTransportInterfaces()
    {
        using var host = new NetworkHost();
        using var client = new NetworkClient();

        Assert.IsAssignableFrom<INetworkHostTransport>(host);
        Assert.IsAssignableFrom<INetworkClientTransport>(client);
        var replicationHost = new TransformReplicationHost((INetworkHostTransport)host);
        var replicationClient = new TransformReplicationClient((INetworkClientTransport)client);
        Assert.Equal(0, replicationHost.LastSnapshotStats.PacketCount);
        Assert.False(replicationClient.IsSessionReady);
    }

    [Fact]
    public void EveryEndpointKindRoundTripsThroughThePlan()
    {
        var members = new[]
        {
            new MigrationMember(Guid.NewGuid(), 1, NetworkEndpoint.Direct("10.0.0.7", 40000)),
            new MigrationMember(Guid.NewGuid(), 2, NetworkEndpoint.Introducer("introducer.example", 7777)),
            new MigrationMember(Guid.NewGuid(), 3, NetworkEndpoint.Steam(76561197960287930)),
            new MigrationMember(Guid.NewGuid(), 4, null)
        };
        var plan = new MigrationPlan(Guid.NewGuid(), 3, 17, members);

        var roundTripped = MigrationMessages.ReadMigrationPlan(MigrationMessages.WriteMigrationPlan(plan));

        Assert.Equal(members, roundTripped.Members);
        Assert.Equal(members.Take(3), roundTripped.Successors);
        Assert.Equal(NetworkEndpointKind.Introducer, roundTripped.Members[1].Endpoint!.Kind);
        Assert.Equal(76561197960287930ul, roundTripped.Members[2].Endpoint!.SteamId);
    }

    [Fact]
    public void MalformedEndpointsAreRejected()
    {
        var plan = new MigrationPlan(
            Guid.NewGuid(),
            1,
            1,
            new[] { new MigrationMember(Guid.NewGuid(), 1, NetworkEndpoint.Steam(5)) });
        var payload = MigrationMessages.WriteMigrationPlan(plan);
        var kindOffset = payload.Length - sizeof(ulong) - 1;
        payload[kindOffset] = 9;

        Assert.Throws<NetworkReplicationException>(() => MigrationMessages.ReadMigrationPlan(payload));
        Assert.Throws<ArgumentOutOfRangeException>(() => NetworkEndpoint.Steam(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => NetworkEndpoint.Direct("10.0.0.1", 0));
        Assert.Throws<ArgumentException>(() => NetworkEndpoint.Introducer(" ", 7777));
    }

    [Fact]
    public void EncryptedRequestsCarryNoMemberToken()
    {
        var migrationPort = TestPorts.ReserveUdpPort();
        var settings = new NetworkSettings(JoinCode: JoinCode.Generate(), MigrationListenPort: migrationPort);
        using var host = new NetworkHost(settings);
        using var client = new NetworkClient(settings);
        var requests = new List<byte[]>();
        client.ConnectionRequestObserver = requests.Add;
        host.Start(0, SessionKey, TransformReplicationMessages.ProtocolVersion);

        client.Connect("127.0.0.1", host.Port, SessionKey, TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => client.IsConnected && host.PeerIds.Count == 1);

        var tokenBytes = client.MemberToken.ToByteArray();
        Assert.NotEmpty(requests);
        Assert.All(requests, request => Assert.False(Contains(request, tokenBytes)));
        var member = host.GetMember(host.PeerIds.Single())!;
        Assert.Equal(client.MemberToken, member.MemberToken);
        Assert.Equal(NetworkEndpoint.Direct("127.0.0.1", migrationPort), member.MigrationEndpoint);
    }

    [Fact]
    public void PlaintextRequestsStillCarryTheMemberToken()
    {
        var settings = new NetworkSettings(MigrationListenPort: TestPorts.ReserveUdpPort());
        using var host = new NetworkHost(settings);
        using var client = new NetworkClient(settings);
        var requests = new List<byte[]>();
        client.ConnectionRequestObserver = requests.Add;
        host.Start(0, SessionKey, TransformReplicationMessages.ProtocolVersion);

        client.Connect("127.0.0.1", host.Port, SessionKey, TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => client.IsConnected && host.PeerIds.Count == 1);

        Assert.Contains(requests, request => Contains(request, client.MemberToken.ToByteArray()));
        Assert.Equal(client.MemberToken, host.GetMember(host.PeerIds.Single())!.MemberToken);
    }

    private static bool Contains(byte[] haystack, byte[] needle)
    {
        return haystack.AsSpan().IndexOf(needle) >= 0;
    }
}
