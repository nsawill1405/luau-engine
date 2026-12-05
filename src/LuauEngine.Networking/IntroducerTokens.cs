namespace LuauEngine.Networking;

internal enum IntroducerRole
{
    Host,
    Client
}

internal static class IntroducerTokens
{
    private const string HostPrefix = "host:";
    private const string ClientPrefix = "client:";
    private const int RoomIdLength = 16;

    public static string CreateHostToken(string roomId)
    {
        return HostPrefix + roomId;
    }

    public static string CreateClientToken(string roomId)
    {
        return ClientPrefix + roomId;
    }

    public static bool TryParse(string? token, out IntroducerRole role, out string roomId)
    {
        role = IntroducerRole.Host;
        roomId = string.Empty;
        if (token == null)
        {
            return false;
        }

        string candidate;
        if (token.StartsWith(HostPrefix, StringComparison.Ordinal))
        {
            role = IntroducerRole.Host;
            candidate = token[HostPrefix.Length..];
        }
        else if (token.StartsWith(ClientPrefix, StringComparison.Ordinal))
        {
            role = IntroducerRole.Client;
            candidate = token[ClientPrefix.Length..];
        }
        else
        {
            return false;
        }

        if (!IsRoomId(candidate))
        {
            return false;
        }

        roomId = candidate;
        return true;
    }

    private static bool IsRoomId(string candidate)
    {
        return candidate.Length == RoomIdLength && candidate.All(char.IsAsciiHexDigitLower);
    }
}
