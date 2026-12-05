using System.Diagnostics;
using LuauEngine.Networking;
using LuauEngine.Networking.Steam;

// manual check against the real Steam client: it starts Steam, makes a lobby with a P2P listen socket,
// then leaves; friends can see the lobby for those few seconds, so it never runs in automated checks
const int SuccessExitCode = 0;
const int FailureExitCode = 1;
const int PollIntervalMs = 20;
TimeSpan lobbyTimeout = TimeSpan.FromSeconds(15);

SteamSettings settings;
try
{
    settings = SteamSettings.FromEnvironment();
}
catch (FormatException exception)
{
    Console.Error.WriteLine(exception.Message);
    return FailureExitCode;
}

using SteamPlatform platform = SteamPlatform.Initialize(settings);
if (!platform.IsAvailable)
{
    Console.Error.WriteLine($"Steam init failed for app {settings.AppId}: {platform.FailureReason}");
    return FailureExitCode;
}

Console.WriteLine($"Steam init worked for app {platform.AppId}. Signed in as {platform.PersonaName}.");
using SteamLobbyHost host = new(platform, new SteamLobbyOptions(SteamLobbyVisibility.Private, 2, "steam-smoke"));
string? lobbyFailure = null;
host.LobbyFailed += reason => lobbyFailure = reason;
host.Start(TransformReplicationMessages.ProtocolVersion);
Console.WriteLine("Opened a P2P listen socket and asked Steam for a private lobby.");

long startedAt = Stopwatch.GetTimestamp();
while (host.LobbyId == 0 && lobbyFailure is null && Stopwatch.GetElapsedTime(startedAt) < lobbyTimeout)
{
    host.Poll();
    Thread.Sleep(PollIntervalMs);
}

if (host.LobbyId == 0)
{
    Console.Error.WriteLine(lobbyFailure ?? "Steam did not create the lobby in time.");
    return FailureExitCode;
}

Console.WriteLine($"Created lobby {host.LobbyId}. Leaving it now.");
host.Stop();
Console.WriteLine("Left the lobby and closed the listen socket.");
return SuccessExitCode;
