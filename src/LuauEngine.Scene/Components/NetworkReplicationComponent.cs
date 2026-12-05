namespace LuauEngine.Scene;

public sealed class NetworkReplicationComponent : EngineComponent
{
    public bool ReplicateTransform { get; set; } = true;

    public bool AssignToJoiningPeer { get; set; }

    public NetworkAuthority Authority { get; set; } = NetworkAuthority.Host;

    // fastest travel the owning client may cover per second before the host clamps and corrects
    public double MaxOwnerSpeed { get; set; } = 20.0;

    public override EngineComponent Clone()
    {
        return new NetworkReplicationComponent
        {
            ReplicateTransform = ReplicateTransform,
            AssignToJoiningPeer = AssignToJoiningPeer,
            Authority = Authority,
            MaxOwnerSpeed = MaxOwnerSpeed
        };
    }
}
