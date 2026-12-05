using LuauEngine.Networking;
using LuauEngine.Scene;

namespace LuauEngine.Gameplay;

public sealed partial class PlaySession
{
    // the session key is constant because the join code is the real secret; it only scopes handshakes
    private const string NetworkConnectionKey = "luau-engine";

    private NetworkHost? hostTransport;
    private TransformReplicationHost? hostReplication;
    private NetworkClient? clientTransport;
    private TransformReplicationClient? clientReplication;
    private NetworkInputState? remoteInputState;
    private NetworkScriptHooks? networkHooks;
    private NetworkHostInputSystem? hostInputSystem;
    private NetworkHostReplicationSystem? hostReplicationSystem;
    private NetworkClientGameSystem? clientSystem;
    private NetworkPlayOptions? networkOptions;

    public TransformReplicationClient? ClientReplication => clientReplication;

    public int? HostPeerCount => hostTransport?.PeerIds.Count;

    private void SetupNetworking(NetworkPlayOptions? network, Action<ScriptLogEntry> scriptLog)
    {
        networkOptions = network;
        if (network is null)
        {
            return;
        }

        NetworkSettings settings = new() { JoinCode = network.JoinCode };
        NetworkSpawnRegistry registry = new();
        if (network.PlayerTemplate is not null)
        {
            registry.Register(network.PlayerTemplate.SpawnKey, network.PlayerTemplate.Components);
        }

        remoteInputState = new NetworkInputState();
        networkHooks = new NetworkScriptHooks
        {
            Mode = network.Mode,
            RemoteInput = remoteInputState,
        };

        if (network.Mode == NetworkPlayMode.Host)
        {
            hostTransport = new NetworkHost(settings);
            hostReplication = new TransformReplicationHost(hostTransport, registry);
            hostInputSystem = new NetworkHostInputSystem(
                hostTransport,
                hostReplication,
                remoteInputState,
                network.PlayerTemplate,
                message => scriptLog(new ScriptLogEntry(ScriptLogLevel.Info, message, null, null, 0, 0)));
            hostReplicationSystem = new NetworkHostReplicationSystem(hostReplication);
            hostTransport.PeerConnected += peerId => hostReplicationSystem.SendFullStateTo(peerId);
            return;
        }

        clientTransport = new NetworkClient(settings);
        clientReplication = new TransformReplicationClient(clientTransport, registry);
        clientReplication.EnableInterpolation(new InterpolationSettings());
        TransformReplicationClient replicationForHooks = clientReplication;
        networkHooks.LocalPeerIdValue = () => replicationForHooks.LocalPeerId;
        clientSystem = new NetworkClientGameSystem(clientTransport, clientReplication);
        clientSystem.Disconnected += reason => NetworkDisconnected?.Invoke(reason);
    }

    private void StartNetworking()
    {
        if (networkOptions is null)
        {
            return;
        }

        if (networkOptions.Mode == NetworkPlayMode.Host)
        {
            hostTransport!.Start(
                networkOptions.Port, NetworkConnectionKey, TransformReplicationMessages.ProtocolVersion);
            hostReplication!.BindScene(World);
            return;
        }

        clientReplication!.AttachWorld(World);
        clientTransport!.Connect(
            networkOptions.Address,
            networkOptions.Port,
            NetworkConnectionKey,
            TransformReplicationMessages.ProtocolVersion);
    }

    private void StopNetworking()
    {
        clientTransport?.Stop();
        hostTransport?.Stop();
    }
}
