namespace LuauEngine.Mcp.Views;

public sealed record NetworkReplicationView(bool ReplicateTransform, bool AssignToJoiningPeer) : ComponentView;
