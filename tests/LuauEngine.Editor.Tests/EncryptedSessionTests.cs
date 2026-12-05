using LuauEngine.Networking;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class EncryptedSessionTests
{
    private const int RoundTripPort = 38401;
    private const int WrongCodePort = 38402;
    private const int PlaintextClientPort = 38403;
    private const int PlaintextHostPort = 38404;
    private const int TamperPort = 38405;
    private const int ReplayPort = 38406;
    private const int PendingSendPort = 38407;
    private const int OverheadPort = 38408;
    private const string SessionKey = "encrypted-session-test";

    [Fact]
    public void ReliableAndSequencedPayloadsRoundTripEncrypted()
    {
        var settings = EncryptedSettings(JoinCode.Generate());
        using var host = new NetworkHost(settings);
        using var client = new NetworkClient(settings);
        var hostReceived = new List<byte[]>();
        var clientReceived = new List<byte[]>();
        host.MessageReceived += (_, payload) => hostReceived.Add(payload);
        client.MessageReceived += payload => clientReceived.Add(payload);
        Connect(host, client, RoundTripPort);
        var peerId = host.PeerIds.Single();

        client.Send(new byte[] { 1, 2, 3 });
        client.SendSequenced(new byte[] { 4, 5 });
        host.Send(peerId, new byte[] { 6 });
        host.SendSequenced(peerId, new byte[] { 7, 8, 9, 10 });
        NetworkTestHelpers.PumpUntil(host, client, () => hostReceived.Count == 2 && clientReceived.Count == 2);

        Assert.True(host.IsEncrypted);
        Assert.True(client.IsEncrypted);
        Assert.Contains(hostReceived, payload => payload.SequenceEqual(new byte[] { 1, 2, 3 }));
        Assert.Contains(hostReceived, payload => payload.SequenceEqual(new byte[] { 4, 5 }));
        Assert.Contains(clientReceived, payload => payload.SequenceEqual(new byte[] { 6 }));
        Assert.Contains(clientReceived, payload => payload.SequenceEqual(new byte[] { 7, 8, 9, 10 }));
    }

    [Fact]
    public void WrongJoinCodeEndsAsAuthenticationFailedOnBothSides()
    {
        using var host = new NetworkHost(EncryptedSettings(JoinCode.Generate()));
        using var client = new NetworkClient(EncryptedSettings(JoinCode.Generate()));
        NetworkDisconnectReason? hostReason = null;
        var peerConnectedCount = 0;
        var clientConnectedCount = 0;
        host.HandshakeFailed += reason => hostReason = reason;
        host.PeerConnected += _ => peerConnectedCount++;
        client.Connected += () => clientConnectedCount++;
        host.Start(WrongCodePort, SessionKey, TransformReplicationMessages.ProtocolVersion);
        client.Connect("127.0.0.1", WrongCodePort, SessionKey, TransformReplicationMessages.ProtocolVersion);

        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => client.LastDisconnectReason != null && hostReason != null);

        Assert.Equal(NetworkDisconnectReason.AuthenticationFailed, client.LastDisconnectReason);
        Assert.Equal(NetworkDisconnectReason.AuthenticationFailed, hostReason);
        Assert.Equal(0, peerConnectedCount);
        Assert.Equal(0, clientConnectedCount);
        Assert.Empty(host.PeerIds);
        Assert.Empty(host.PendingPeerIds);
        Assert.Equal(NetworkSessionState.Idle, client.State);
    }

    [Fact]
    public void PlaintextClientIsRejectedByEncryptedHost()
    {
        using var host = new NetworkHost(EncryptedSettings(JoinCode.Generate()));
        using var client = new NetworkClient();
        var peerConnectedCount = 0;
        host.PeerConnected += _ => peerConnectedCount++;
        host.Start(PlaintextClientPort, SessionKey, TransformReplicationMessages.ProtocolVersion);
        client.Connect("127.0.0.1", PlaintextClientPort, SessionKey, TransformReplicationMessages.ProtocolVersion);

        NetworkTestHelpers.PumpUntil(host, client, () => client.LastDisconnectReason != null);

        Assert.Equal(NetworkDisconnectReason.Rejected, client.LastDisconnectReason);
        Assert.Equal(0, peerConnectedCount);
    }

    [Fact]
    public void EncryptedClientIsRejectedByPlaintextHost()
    {
        using var host = new NetworkHost();
        using var client = new NetworkClient(EncryptedSettings(JoinCode.Generate()));
        host.Start(PlaintextHostPort, SessionKey, TransformReplicationMessages.ProtocolVersion);
        client.Connect("127.0.0.1", PlaintextHostPort, SessionKey, TransformReplicationMessages.ProtocolVersion);

        NetworkTestHelpers.PumpUntil(host, client, () => client.LastDisconnectReason != null);

        Assert.Equal(NetworkDisconnectReason.Rejected, client.LastDisconnectReason);
        Assert.Empty(host.PeerIds);
    }

    [Fact]
    public void TamperedCiphertextIsDroppedAndDisconnectsBothSides()
    {
        var settings = EncryptedSettings(JoinCode.Generate());
        using var host = new NetworkHost(settings);
        using var client = new NetworkClient(settings);
        var hostReceivedCount = 0;
        NetworkDisconnectReason? hostReason = null;
        host.MessageReceived += (_, _) => hostReceivedCount++;
        host.PeerDisconnected += (_, reason) => hostReason = reason;
        Connect(host, client, TamperPort);

        client.OutgoingFrameFilter = frame =>
        {
            var tampered = frame.ToArray();
            tampered[^1] ^= 0x01;
            return tampered;
        };
        client.Send(new byte[] { 1, 2, 3 });
        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => client.LastDisconnectReason != null && hostReason != null);

        Assert.Equal(0, hostReceivedCount);
        Assert.Equal(NetworkDisconnectReason.AuthenticationFailed, hostReason);
        Assert.Equal(NetworkDisconnectReason.AuthenticationFailed, client.LastDisconnectReason);
        Assert.Empty(host.PeerIds);
    }

    [Fact]
    public void ReplayedFrameIsDroppedWithoutEndingTheSession()
    {
        var settings = EncryptedSettings(JoinCode.Generate());
        using var host = new NetworkHost(settings);
        using var client = new NetworkClient(settings);
        var hostReceived = new List<byte>();
        host.MessageReceived += (_, payload) => hostReceived.Add(payload[0]);
        Connect(host, client, ReplayPort);
        byte[]? capturedFrame = null;
        client.OutgoingFrameFilter = frame =>
        {
            capturedFrame = frame;
            return frame;
        };
        client.SendSequenced(new byte[] { 1 });
        NetworkTestHelpers.PumpUntil(host, client, () => hostReceived.Count == 1);

        client.OutgoingFrameFilter = _ => capturedFrame!;
        client.SendSequenced(new byte[] { 2 });
        client.OutgoingFrameFilter = null;
        client.SendSequenced(new byte[] { 3 });
        NetworkTestHelpers.PumpUntil(host, client, () => hostReceived.Count == 2);
        NetworkTestHelpers.PumpFor(host, client, 10);

        Assert.Equal(new byte[] { 1, 3 }, hostReceived);
        Assert.True(client.IsConnected);
        Assert.Single(host.PeerIds);
    }

    [Fact]
    public void HostCannotSendToPeerBeforeItsHandshakeCompletes()
    {
        var settings = EncryptedSettings(JoinCode.Generate());
        using var host = new NetworkHost(settings);
        using var client = new NetworkClient(settings);
        var peerConnectedCount = 0;
        host.PeerConnected += _ => peerConnectedCount++;
        host.Start(PendingSendPort, SessionKey, TransformReplicationMessages.ProtocolVersion);
        client.Connect("127.0.0.1", PendingSendPort, SessionKey, TransformReplicationMessages.ProtocolVersion);
        // only the host polls so the client never answers ServerHello yet
        PumpHostUntil(host, () => host.PendingPeerIds.Count == 1);
        var pendingPeerId = host.PendingPeerIds.Single();

        var exception = Assert.Throws<InvalidOperationException>(() => host.Send(pendingPeerId, new byte[] { 1 }));

        Assert.Contains("handshake", exception.Message, StringComparison.Ordinal);
        Assert.Equal(0, peerConnectedCount);
        Assert.Empty(host.PeerIds);
        Assert.False(client.IsConnected);
        NetworkTestHelpers.PumpUntil(host, client, () => client.IsConnected && peerConnectedCount == 1);
        Assert.Empty(host.PendingPeerIds);
    }

    [Fact]
    public void EncryptedSequencedPayloadLimitAccountsForCipherOverhead()
    {
        var settings = EncryptedSettings(JoinCode.Generate());
        using var host = new NetworkHost(settings);
        using var client = new NetworkClient(settings);
        byte[]? receivedPayload = null;
        client.MessageReceived += payload => receivedPayload = payload;
        Connect(host, client, OverheadPort);
        var peerId = host.PeerIds.Single();
        var maxPayloadBytes = host.GetMaxSequencedPayloadSize(peerId);

        host.SendSequenced(peerId, new byte[maxPayloadBytes]);

        NetworkTestHelpers.PumpUntil(host, client, () => receivedPayload != null);
        Assert.Equal(maxPayloadBytes, receivedPayload!.Length);
        Assert.Equal(1 + 8 + 16, SecureFrames.DataOverheadBytes);
    }

    internal static NetworkSettings EncryptedSettings(JoinCode joinCode)
    {
        return new NetworkSettings(JoinCode: joinCode);
    }

    private static void Connect(NetworkHost host, NetworkClient client, int port)
    {
        host.Start(port, SessionKey, TransformReplicationMessages.ProtocolVersion);
        client.Connect("127.0.0.1", port, SessionKey, TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => client.IsConnected && host.PeerIds.Count == 1);
    }

    private static void PumpHostUntil(NetworkHost host, Func<bool> completed)
    {
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (!completed() && DateTime.UtcNow < deadline)
        {
            host.Poll();
            Thread.Sleep(5);
        }

        Assert.True(completed(), "Timed out waiting for host network state.");
    }
}
