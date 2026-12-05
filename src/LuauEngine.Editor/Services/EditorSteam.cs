using LuauEngine.Networking.Steam;

namespace LuauEngine.Editor.Services;

// the editor's Steam start-up, run on first use; a bad app id setting becomes an unavailable platform
internal static class EditorSteam
{
    public static SteamPlatform StartPlatform()
    {
        SteamSettings settings;
        try
        {
            settings = SteamSettings.FromEnvironment();
        }
        catch (FormatException exception)
        {
            return SteamPlatform.Unavailable(SteamSettings.SpacewarAppId, exception.Message);
        }

        return SteamPlatform.Initialize(settings);
    }
}
