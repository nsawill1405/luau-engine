using System.Globalization;
using Steamworks;

namespace LuauEngine.Networking.Steam;

// the real backend over Steamworks.NET; every Steamworks type stays inside this assembly
internal sealed partial class SteamworksBackend : ISteamBackend
{
    private readonly Callback<LobbyEnter_t> _lobbyEnterCallback;
    private readonly Callback<GameLobbyJoinRequested_t> _joinRequestedCallback;
    private readonly Callback<SteamNetConnectionStatusChangedCallback_t> _connectionStatusCallback;
    private readonly CallResult<LobbyCreated_t> _lobbyCreatedResult;
    private bool _disposed;

    private SteamworksBackend()
    {
        _lobbyEnterCallback = Callback<LobbyEnter_t>.Create(HandleLobbyEnter);
        _joinRequestedCallback = Callback<GameLobbyJoinRequested_t>.Create(HandleJoinRequested);
        _connectionStatusCallback = Callback<SteamNetConnectionStatusChangedCallback_t>.Create(
            HandleConnectionStatusChanged);
        _lobbyCreatedResult = CallResult<LobbyCreated_t>.Create(HandleLobbyCreated);
    }

    public event Action<ulong, bool>? LobbyCreated;

    public event Action<ulong, bool>? LobbyEntered;

    public event Action<ulong>? LobbyJoinRequested;

    public event Action<SteamConnectionStatus>? ConnectionStatusChanged;

    public ulong LocalSteamId => SteamUser.GetSteamID().m_SteamID;

    public string PersonaName => SteamFriends.GetPersonaName();

    // returns null with a reason instead of throwing so a missing Steam never takes the editor down
    public static SteamworksBackend? TryInitialize(uint appId, out string failureReason)
    {
        var appIdText = appId.ToString(CultureInfo.InvariantCulture);
        try
        {
            // the env vars stand in for steam_appid.txt so nothing has to sit next to the executable
            SteamNativeResolver.Register();
            NativeEnvironment.Set("SteamAppId", appIdText);
            NativeEnvironment.Set("SteamGameId", appIdText);
            var result = SteamAPI.InitEx(out var message);
            if (result != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
            {
                failureReason = DescribeInitFailure(result, message);
                return null;
            }
        }
        catch (Exception exception) when (IsNativeLoadFailure(exception))
        {
            failureReason = "The Steam library could not be loaded: " + exception.Message;
            return null;
        }

        SteamNetworkingUtils.InitRelayNetworkAccess();
        failureReason = string.Empty;
        return new SteamworksBackend();
    }

    public void RunCallbacks()
    {
        SteamAPI.RunCallbacks();
    }

    public void CreateLobby(SteamLobbyVisibility visibility, int maxMembers)
    {
        var call = SteamMatchmaking.CreateLobby(ToLobbyType(visibility), maxMembers);
        _lobbyCreatedResult.Set(call);
    }

    public void JoinLobby(ulong lobbyId)
    {
        SteamMatchmaking.JoinLobby(new CSteamID(lobbyId));
    }

    public void LeaveLobby(ulong lobbyId)
    {
        SteamMatchmaking.LeaveLobby(new CSteamID(lobbyId));
    }

    public string GetLobbyData(ulong lobbyId, string key)
    {
        return SteamMatchmaking.GetLobbyData(new CSteamID(lobbyId), key);
    }

    public bool SetLobbyData(ulong lobbyId, string key, string value)
    {
        return SteamMatchmaking.SetLobbyData(new CSteamID(lobbyId), key, value);
    }

    public IReadOnlyList<ulong> GetLobbyMembers(ulong lobbyId)
    {
        var lobby = new CSteamID(lobbyId);
        var memberCount = SteamMatchmaking.GetNumLobbyMembers(lobby);
        var members = new List<ulong>();
        for (var index = 0; index < memberCount; index++)
        {
            members.Add(SteamMatchmaking.GetLobbyMemberByIndex(lobby, index).m_SteamID);
        }

        return members;
    }

    public ulong GetLobbyOwner(ulong lobbyId)
    {
        return SteamMatchmaking.GetLobbyOwner(new CSteamID(lobbyId)).m_SteamID;
    }

    public bool SetLobbyOwner(ulong lobbyId, ulong newOwnerSteamId)
    {
        return SteamMatchmaking.SetLobbyOwner(new CSteamID(lobbyId), new CSteamID(newOwnerSteamId));
    }

    public void OpenInviteOverlay(ulong lobbyId)
    {
        SteamFriends.ActivateGameOverlayInviteDialog(new CSteamID(lobbyId));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _lobbyEnterCallback.Dispose();
        _joinRequestedCallback.Dispose();
        _connectionStatusCallback.Dispose();
        _lobbyCreatedResult.Dispose();
        SteamAPI.Shutdown();
    }

    private void HandleLobbyCreated(LobbyCreated_t result, bool ioFailure)
    {
        var succeeded = !ioFailure && result.m_eResult == EResult.k_EResultOK;
        LobbyCreated?.Invoke(succeeded ? result.m_ulSteamIDLobby : 0, succeeded);
    }

    private void HandleLobbyEnter(LobbyEnter_t result)
    {
        var success = (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess;
        LobbyEntered?.Invoke(result.m_ulSteamIDLobby, result.m_EChatRoomEnterResponse == success);
    }

    private void HandleJoinRequested(GameLobbyJoinRequested_t request)
    {
        LobbyJoinRequested?.Invoke(request.m_steamIDLobby.m_SteamID);
    }

    private static ELobbyType ToLobbyType(SteamLobbyVisibility visibility)
    {
        return visibility switch
        {
            SteamLobbyVisibility.Private => ELobbyType.k_ELobbyTypePrivate,
            SteamLobbyVisibility.Public => ELobbyType.k_ELobbyTypePublic,
            _ => ELobbyType.k_ELobbyTypeFriendsOnly
        };
    }

    private static string DescribeInitFailure(ESteamAPIInitResult result, string message)
    {
        var reason = result switch
        {
            ESteamAPIInitResult.k_ESteamAPIInitResult_NoSteamClient => "Steam is not running or not logged in",
            ESteamAPIInitResult.k_ESteamAPIInitResult_VersionMismatch =>
                "the Steam client is older than the Steam library",
            _ => "Steam failed to initialize"
        };
        return string.IsNullOrWhiteSpace(message) ? reason + "." : reason + ": " + message;
    }

    private static bool IsNativeLoadFailure(Exception exception)
    {
        return exception is DllNotFoundException
            or EntryPointNotFoundException
            or BadImageFormatException
            or TypeInitializationException
            or InvalidOperationException;
    }
}
