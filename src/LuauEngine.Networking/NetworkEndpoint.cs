namespace LuauEngine.Networking;

public enum NetworkEndpointKind : byte
{
    Direct = 1,
    Introducer = 2,
    Steam = 3
}

// where a member can be reached if it takes over as host; the kind decides which fields mean anything
public sealed record NetworkEndpoint
{
    private NetworkEndpoint(NetworkEndpointKind kind, string host, int port, ulong steamId)
    {
        Kind = kind;
        Host = host;
        Port = port;
        SteamId = steamId;
    }

    public NetworkEndpointKind Kind { get; }

    public string Host { get; }

    public int Port { get; }

    public ulong SteamId { get; }

    public static NetworkEndpoint Direct(string address, int port)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(address);
        RequirePort(port);
        return new NetworkEndpoint(NetworkEndpointKind.Direct, address, port, 0);
    }

    // members of an introducer session are found through the same introducer and room, not by address
    public static NetworkEndpoint Introducer(string introducerHost, int introducerPort)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(introducerHost);
        RequirePort(introducerPort);
        return new NetworkEndpoint(NetworkEndpointKind.Introducer, introducerHost, introducerPort, 0);
    }

    public static NetworkEndpoint Steam(ulong steamId)
    {
        if (steamId == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(steamId), "A Steam endpoint needs a Steam id.");
        }

        return new NetworkEndpoint(NetworkEndpointKind.Steam, string.Empty, 0, steamId);
    }

    public override string ToString()
    {
        return Kind switch
        {
            NetworkEndpointKind.Direct => $"direct {Host}:{Port}",
            NetworkEndpointKind.Introducer => $"introducer {Host}:{Port}",
            _ => $"steam {SteamId}"
        };
    }

    private static void RequirePort(int port)
    {
        if (port is < 1 or > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(port));
        }
    }
}
