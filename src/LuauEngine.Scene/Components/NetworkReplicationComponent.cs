namespace LuauEngine.Scene;

public sealed class NetworkReplicationComponent : EngineComponent
{
    public bool ReplicateTransform { get; set; } = true;

    public bool AssignToJoiningPeer { get; set; }

    public override EngineComponent Clone()
    {
        return new NetworkReplicationComponent
        {
            ReplicateTransform = ReplicateTransform,
            AssignToJoiningPeer = AssignToJoiningPeer
        };
    }
}
