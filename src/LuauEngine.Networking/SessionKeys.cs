namespace LuauEngine.Networking;

internal sealed class SessionKeys
{
    public SessionKeys(byte[] clientToHost, byte[] hostToClient, byte[] confirm)
    {
        ClientToHost = clientToHost;
        HostToClient = hostToClient;
        Confirm = confirm;
    }

    public byte[] ClientToHost { get; }

    public byte[] HostToClient { get; }

    public byte[] Confirm { get; }
}
