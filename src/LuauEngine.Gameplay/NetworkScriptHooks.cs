using LuauEngine.Networking;
namespace LuauEngine.Gameplay;

// what the net api needs to know about the session around the scripts; null input state means offline
public sealed class NetworkScriptHooks
{
    public NetworkPlayMode Mode { get; set; } = NetworkPlayMode.Offline;

    public NetworkInputState? RemoteInput { get; init; }

    public Func<int?>? LocalPeerId { get; set; }

    // null means every unowned entity reads local input (offline play and the original host).
    // after a host migration it becomes the new host's own network ids, so only the entities this
    // machine owned before the migration read local input and everyone else's stay neutral
    public IReadOnlyCollection<uint>? DrivenNetworkIds { get; set; }

    // the session's copy of synced script instance fields: filled from the wire on clients,
    // read when a migration turns this machine into the host and instances restart
    public ScriptStateStore ScriptStates { get; } = new();

    // playsession fills this in after the replication client exists
    internal Func<int?>? LocalPeerIdValue
    {
        set => LocalPeerId = value;
    }
}
