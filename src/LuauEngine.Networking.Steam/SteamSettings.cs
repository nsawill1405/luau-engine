using System.Globalization;

namespace LuauEngine.Networking.Steam;

// app 480 is Valve's Spacewar test app, which any Steam account can use for lobbies and P2P
public sealed record SteamSettings(uint AppId = SteamSettings.SpacewarAppId)
{
    public const uint SpacewarAppId = 480;
    public const string AppIdVariable = "LUAU_ENGINE_STEAM_APP_ID";

    // the env var wins over the default so a real app id never has to be committed
    public static SteamSettings FromEnvironment()
    {
        return Parse(Environment.GetEnvironmentVariable(AppIdVariable));
    }

    public static SteamSettings Parse(string? configured)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            return new SteamSettings();
        }

        if (!uint.TryParse(configured, NumberStyles.None, CultureInfo.InvariantCulture, out var appId) || appId == 0)
        {
            throw new FormatException($"{AppIdVariable} must be a positive whole number, not '{configured}'.");
        }

        return new SteamSettings(appId);
    }
}
