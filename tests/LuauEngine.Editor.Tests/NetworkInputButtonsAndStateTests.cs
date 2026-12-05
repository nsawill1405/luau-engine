using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

// input buttons and reliable shared state replication
public sealed class NetworkInputButtonsAndStateTests
{
    private const int StatePort = 38550;

    [Fact]
    public void InputCommandRoundTripsButtons()
    {
        ClientInputCommand command = new(7, new Vector3(0.5, 0.0, -0.5))
        {
            Buttons = NetworkButtons.Jump | NetworkButtons.Interact
        };

        byte[] payload = TransformReplicationMessages.WriteInputCommand(command);
        ClientInputCommand read = TransformReplicationMessages.ReadInputCommand(payload);

        Assert.Equal(7u, read.Sequence);
        Assert.Equal(NetworkButtons.Jump | NetworkButtons.Interact, read.Buttons);
    }

    [Fact]
    public void InputCommandDefaultsToNoButtons()
    {
        ClientInputCommand command = new(1, Vector3.Zero);

        byte[] payload = TransformReplicationMessages.WriteInputCommand(command);
        ClientInputCommand read = TransformReplicationMessages.ReadInputCommand(payload);

        Assert.Equal(0u, read.Buttons);
    }

    [Fact]
    public void InputCommandRejectsUnknownButtonBits()
    {
        ClientInputCommand command = new(1, Vector3.Zero) { Buttons = NetworkButtons.KnownMask };
        byte[] payload = TransformReplicationMessages.WriteInputCommand(command);
        // set a bit beyond the known mask by rewriting the trailing button bytes
        int buttonOffset = payload.Length - 4;
        payload[buttonOffset] = 0x10;

        Assert.Throws<NetworkReplicationException>(() => TransformReplicationMessages.ReadInputCommand(payload));
    }

    [Fact]
    public void SharedStateRoundTripsEveryKind()
    {
        Dictionary<string, SharedStateValue> entries = new()
        {
            ["coins"] = SharedStateValue.FromNumber(3.0),
            ["level"] = SharedStateValue.FromString("two"),
            ["won"] = SharedStateValue.FromBoolean(true),
            ["gone"] = SharedStateValue.RemovedEntry,
        };

        byte[] payload = SharedStateMessages.Write(entries);
        IReadOnlyDictionary<string, SharedStateValue> read = SharedStateMessages.Read(payload);

        Assert.Equal(4, read.Count);
        Assert.Equal(3.0, read["coins"].Number);
        Assert.Equal("two", read["level"].Text);
        Assert.True(read["won"].Flag);
        Assert.Equal(SharedStateValueKind.Removed, read["gone"].Kind);
    }

    [Fact]
    public void SharedStateWriteThrowsBeyondKeyCap()
    {
        Dictionary<string, SharedStateValue> entries = new();
        for (int index = 0; index < SharedStateMessages.MaxKeys + 1; index++)
        {
            entries["key" + index] = SharedStateValue.FromNumber(index);
        }

        Assert.Throws<InvalidOperationException>(() => SharedStateMessages.Write(entries));
    }

    [Fact]
    public void SharedStateWriteThrowsBeyondStringCap()
    {
        Dictionary<string, SharedStateValue> entries = new()
        {
            ["big"] = SharedStateValue.FromString(new string('x', SharedStateMessages.MaxStringBytes + 1)),
        };

        Assert.Throws<InvalidOperationException>(() => SharedStateMessages.Write(entries));
    }

    [Fact]
    public void SharedStateReachesClientAndLateJoinerGetsFullCopy()
    {
        NetworkSettings settings = EncryptedSessionTests.EncryptedSettings(JoinCode.Generate());
        using NetworkHost host = new(settings);
        using NetworkClient client = new(settings);
        TransformReplicationHost replicationHost = new(host);
        TransformReplicationClient replicationClient = new(client);
        replicationClient.AttachWorld(SceneWorldFactory.CreateWorld(new SceneDocument()));
        replicationHost.BindScene(SceneWorldFactory.CreateWorld(new SceneDocument()));
        host.Start(StatePort, "state-test", TransformReplicationMessages.ProtocolVersion);
        client.Connect("127.0.0.1", StatePort, "state-test", TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => replicationClient.LocalPeerId != null);

        Dictionary<string, SharedStateValue>? received = null;
        replicationClient.SharedStateReceived += entries =>
            received = new Dictionary<string, SharedStateValue>(entries);

        Dictionary<string, SharedStateValue> diff = new()
        {
            ["coins"] = SharedStateValue.FromNumber(5.0),
        };
        replicationHost.SendSharedStateToAll(diff);
        NetworkTestHelpers.PumpUntil(host, client, () => received != null);
        Assert.Equal(5.0, received!["coins"].Number);

        // a second client joining late gets a full copy addressed to it alone
        using NetworkClient lateClient = new(settings);
        TransformReplicationClient lateReplication = new(lateClient);
        lateReplication.AttachWorld(SceneWorldFactory.CreateWorld(new SceneDocument()));
        Dictionary<string, SharedStateValue>? lateReceived = null;
        lateReplication.SharedStateReceived += entries =>
            lateReceived = new Dictionary<string, SharedStateValue>(entries);
        host.PeerConnected += peerId =>
        {
            Dictionary<string, SharedStateValue> full = new()
            {
                ["coins"] = SharedStateValue.FromNumber(5.0),
                ["won"] = SharedStateValue.FromBoolean(false),
            };
            replicationHost.SendSharedStateTo(peerId, full);
        };
        lateClient.Connect("127.0.0.1", StatePort, "state-test", TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, lateClient, () => lateReceived != null);

        Assert.Equal(2, lateReceived!.Count);
        Assert.Equal(5.0, lateReceived["coins"].Number);
    }
}
