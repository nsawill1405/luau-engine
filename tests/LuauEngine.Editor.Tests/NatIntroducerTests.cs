using LuauEngine.Introducer;
using LuauEngine.Networking;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class NatIntroducerTests
{
    private const int IntroducedHostPort = 38421;
    private const int IntroducedIntroducerPort = 38422;
    private const int UnknownRoomIntroducerPort = 38423;
    private const int ExpiredHostPort = 38424;
    private const int ExpiredIntroducerPort = 38425;
    private const int PlaintextHostPort = 38426;
    private const string SessionKey = "introducer-test";
    private const string Loopback = "127.0.0.1";

    [Fact]
    public void ClientReachesHostThroughIntroducerWithEncryptedSession()
    {
        var settings = EncryptedSessionTests.EncryptedSettings(JoinCode.Generate());
        using var introducer = new NatIntroducer();
        using var host = new NetworkHost(settings);
        using var client = new NetworkClient(settings);
        var hostReceived = new List<byte[]>();
        host.MessageReceived += (_, payload) => hostReceived.Add(payload);
        introducer.Start(IntroducedIntroducerPort);
        host.Start(IntroducedHostPort, SessionKey, TransformReplicationMessages.ProtocolVersion);
        host.RegisterWithIntroducer(Loopback, IntroducedIntroducerPort);
        PumpUntil(introducer, host, null, () => introducer.RegisteredRoomCount == 1);

        client.ConnectThroughIntroducer(
            Loopback,
            IntroducedIntroducerPort,
            SessionKey,
            TransformReplicationMessages.ProtocolVersion);
        Assert.True(client.IsAwaitingIntroduction);
        PumpUntil(introducer, host, client, () => client.IsConnected && host.PeerIds.Count == 1);
        client.Send(new byte[] { 42 });
        PumpUntil(introducer, host, client, () => hostReceived.Count == 1);

        Assert.True(introducer.IntroductionCount >= 1);
        Assert.False(client.IsAwaitingIntroduction);
        Assert.True(client.IsEncrypted);
        Assert.Equal(new byte[] { 42 }, hostReceived.Single());
    }

    [Fact]
    public void UnknownRoomEndsAsIntroductionFailed()
    {
        using var introducer = new NatIntroducer();
        using var client = new NetworkClient(ShortIntroductionSettings(JoinCode.Generate()));
        introducer.Start(UnknownRoomIntroducerPort);

        client.ConnectThroughIntroducer(
            Loopback,
            UnknownRoomIntroducerPort,
            SessionKey,
            TransformReplicationMessages.ProtocolVersion);
        PumpUntil(introducer, null, client, () => client.LastDisconnectReason != null);

        Assert.Equal(NetworkDisconnectReason.IntroductionFailed, client.LastDisconnectReason);
        Assert.Equal(NetworkSessionState.Idle, client.State);
        Assert.Equal(0, introducer.IntroductionCount);
    }

    [Fact]
    public void ExpiredRegistrationIsNotIntroduced()
    {
        var joinCode = JoinCode.Generate();
        using var introducer = new NatIntroducer(TimeSpan.FromMilliseconds(200));
        using var host = new NetworkHost(EncryptedSessionTests.EncryptedSettings(joinCode));
        using var client = new NetworkClient(ShortIntroductionSettings(joinCode));
        introducer.Start(ExpiredIntroducerPort);
        host.Start(ExpiredHostPort, SessionKey, TransformReplicationMessages.ProtocolVersion);
        host.RegisterWithIntroducer(Loopback, ExpiredIntroducerPort);
        PumpUntil(introducer, host, null, () => introducer.RegisteredRoomCount == 1);

        // the host refreshes far less often than this introducer forgets rooms
        PumpUntil(introducer, host, null, () => introducer.RegisteredRoomCount == 0);
        client.ConnectThroughIntroducer(
            Loopback,
            ExpiredIntroducerPort,
            SessionKey,
            TransformReplicationMessages.ProtocolVersion);
        PumpUntil(introducer, host, client, () => client.LastDisconnectReason != null);

        Assert.Equal(NetworkDisconnectReason.IntroductionFailed, client.LastDisconnectReason);
        Assert.Equal(0, introducer.IntroductionCount);
        Assert.Empty(host.PeerIds);
    }

    [Fact]
    public void IntroducerRequiresAJoinCodeOnBothSides()
    {
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        host.Start(PlaintextHostPort, SessionKey, TransformReplicationMessages.ProtocolVersion);

        Assert.Throws<InvalidOperationException>(() => host.RegisterWithIntroducer(Loopback, 7777));
        Assert.Throws<InvalidOperationException>(() => client.ConnectThroughIntroducer(
            Loopback,
            7777,
            SessionKey,
            TransformReplicationMessages.ProtocolVersion));
        Assert.False(client.IsRunning);
    }

    [Fact]
    public void IntroducerTokensRejectMalformedRoomIds()
    {
        var roomId = JoinCode.Generate().RoomId;

        var hostToken = IntroducerTokens.CreateHostToken(roomId);
        var clientToken = IntroducerTokens.CreateClientToken(roomId);

        Assert.True(IntroducerTokens.TryParse(hostToken, out var hostRole, out var hostRoom));
        Assert.True(IntroducerTokens.TryParse(clientToken, out var clientRole, out _));
        Assert.Equal(IntroducerRole.Host, hostRole);
        Assert.Equal(IntroducerRole.Client, clientRole);
        Assert.Equal(roomId, hostRoom);
        Assert.False(IntroducerTokens.TryParse("host:" + roomId.ToUpperInvariant(), out _, out _));
        Assert.False(IntroducerTokens.TryParse("host:abc", out _, out _));
        Assert.False(IntroducerTokens.TryParse("peer:" + roomId, out _, out _));
        Assert.False(IntroducerTokens.TryParse(null, out _, out _));
    }

    [Fact]
    public void CommandLineDefaultsAndValidatesPort()
    {
        Assert.Equal(IntroducerCommandLine.DefaultPort, IntroducerCommandLine.ParsePort(Array.Empty<string>()));
        Assert.Equal(9000, IntroducerCommandLine.ParsePort(new[] { "--port", "9000" }));
        Assert.Throws<ArgumentException>(() => IntroducerCommandLine.ParsePort(new[] { "--port", "0" }));
        Assert.Throws<ArgumentException>(() => IntroducerCommandLine.ParsePort(new[] { "--port", "70000" }));
        Assert.Throws<ArgumentException>(() => IntroducerCommandLine.ParsePort(new[] { "--port" }));
        Assert.Throws<ArgumentException>(() => IntroducerCommandLine.ParsePort(new[] { "--host", "1" }));
    }

    private static NetworkSettings ShortIntroductionSettings(JoinCode joinCode)
    {
        return new NetworkSettings(IntroductionTimeoutMs: 600, JoinCode: joinCode);
    }

    private static void PumpUntil(
        NatIntroducer introducer,
        NetworkHost? host,
        NetworkClient? client,
        Func<bool> completed)
    {
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (!completed() && DateTime.UtcNow < deadline)
        {
            introducer.Poll();
            host?.Poll();
            client?.Poll();
            Thread.Sleep(5);
        }

        Assert.True(completed(), "Timed out waiting for introducer state.");
    }
}
