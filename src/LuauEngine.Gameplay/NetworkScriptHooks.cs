namespace LuauEngine.Gameplay;

// what the net api needs to know about the session around the scripts; null input state means offline
public sealed class NetworkScriptHooks
{
    public NetworkPlayMode Mode { get; init; } = NetworkPlayMode.Offline;

    public NetworkInputState? RemoteInput { get; init; }

    public Func<int?>? LocalPeerId { get; set; }

    // playsession fills this in after the replication client exists
    internal Func<int?>? LocalPeerIdValue
    {
        set => LocalPeerId = value;
    }
}
