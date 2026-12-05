using LuauEngine.Networking;
using Xunit;

namespace LuauEngine.Editor.Tests;

// hosts and introducers started on port 0 bind a free port the os picks, so test runs never share one
public sealed class NetworkPortTests
{
    private const string SessionKey = "port-test";

    [Fact]
    public void TwoHostsOnPortZeroGetDifferentPortsAndBothAcceptAClient()
    {
        using NetworkHost firstHost = new();
        using NetworkHost secondHost = new();
        using NetworkClient firstClient = new();
        using NetworkClient secondClient = new();
        firstHost.Start(0, SessionKey, TransformReplicationMessages.ProtocolVersion);
        secondHost.Start(0, SessionKey, TransformReplicationMessages.ProtocolVersion);

        Assert.NotEqual(0, firstHost.Port);
        Assert.NotEqual(0, secondHost.Port);
        Assert.NotEqual(firstHost.Port, secondHost.Port);

        firstClient.Connect("127.0.0.1", firstHost.Port, SessionKey, TransformReplicationMessages.ProtocolVersion);
        secondClient.Connect("127.0.0.1", secondHost.Port, SessionKey, TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(
            firstHost,
            firstClient,
            () => firstClient.IsConnected && firstHost.PeerIds.Count == 1);
        NetworkTestHelpers.PumpUntil(
            secondHost,
            secondClient,
            () => secondClient.IsConnected && secondHost.PeerIds.Count == 1);

        Assert.Single(firstHost.PeerIds);
        Assert.Single(secondHost.PeerIds);
    }

    [Fact]
    public void PortIsZeroUntilTheHostStartsAndAfterItStops()
    {
        using NetworkHost host = new();
        using NatIntroducer introducer = new();
        Assert.Equal(0, host.Port);
        Assert.Equal(0, introducer.Port);

        host.Start(0, SessionKey, TransformReplicationMessages.ProtocolVersion);
        introducer.Start(0);
        Assert.NotEqual(0, host.Port);
        Assert.NotEqual(0, introducer.Port);
        Assert.NotEqual(host.Port, introducer.Port);

        host.Stop();
        introducer.Stop();
        Assert.Equal(0, host.Port);
        Assert.Equal(0, introducer.Port);
    }

    [Fact]
    public void ReservedPortsInOneCallAreDistinct()
    {
        int[] ports = TestPorts.ReserveUdpPorts(4);

        Assert.Equal(4, ports.Distinct().Count());
        Assert.All(ports, port => Assert.InRange(port, 1, ushort.MaxValue));
    }
}
