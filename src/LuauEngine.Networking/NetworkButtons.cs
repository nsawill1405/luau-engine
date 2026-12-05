namespace LuauEngine.Networking;

// button bits carried in client input commands; unknown bits are rejected as malformed input
public static class NetworkButtons
{
    public const uint Jump = 1u;
    public const uint Fire = 2u;
    public const uint Interact = 4u;
    public const uint KnownMask = Jump | Fire | Interact;

    public static bool IsValid(uint buttons)
    {
        return (buttons & ~KnownMask) == 0;
    }
}
