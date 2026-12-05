namespace LuauEngine.Networking;

public sealed class NetworkReplicationException : Exception
{
    public NetworkReplicationException(string message)
        : base(message)
    {
    }

    public NetworkReplicationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
