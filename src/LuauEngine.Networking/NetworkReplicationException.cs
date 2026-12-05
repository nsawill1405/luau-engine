namespace LuauEngine.Networking;

public sealed class NetworkReplicationException : Exception
{
    public NetworkReplicationException(string message)
        : base(message)
    {
    }
}
