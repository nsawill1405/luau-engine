using System.Globalization;

namespace LuauEngine.Networking.Steam;

// Steam starts a game with "+connect_lobby <id>" when a player accepts an invite while it is closed
public static class SteamLaunchArguments
{
    public const string ConnectLobbyArgument = "+connect_lobby";

    public static bool TryGetConnectLobby(IReadOnlyList<string> arguments, out ulong lobbyId)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        lobbyId = 0;
        for (var index = 0; index < arguments.Count - 1; index++)
        {
            if (arguments[index] != ConnectLobbyArgument)
            {
                continue;
            }

            return TryParseLobbyId(arguments[index + 1], out lobbyId);
        }

        return false;
    }

    public static bool TryParseLobbyId(string? text, out ulong lobbyId)
    {
        var trimmed = text?.Trim() ?? string.Empty;
        var parsed = ulong.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out lobbyId);
        return parsed && lobbyId != 0;
    }
}
