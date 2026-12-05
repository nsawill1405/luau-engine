using LuauEngine.Networking.Steam;

namespace LuauEngine.Editor.Tests;

// an in-process stand-in for Steam: users, lobbies and P2P connections, with callbacks queued per user
internal sealed class FakeSteamNetwork
{
    private readonly List<(FakeSteamConnection Target, byte[] Frame)> _heldUnreliable = new();
    private ulong _nextSteamId = 76561198000000001;
    private ulong _nextLobbyId = 109775240000000001;
    private uint _nextHandle = 1;

    public Dictionary<ulong, FakeSteamBackend> Users { get; } = new();

    public Dictionary<ulong, FakeSteamLobby> Lobbies { get; } = new();

    // when set, unreliable messages wait in a list so tests can deliver them out of order
    public bool HoldUnreliable { get; set; }

    public FakeSteamBackend AddUser(string personaName)
    {
        var user = new FakeSteamBackend(this, _nextSteamId++, personaName);
        Users.Add(user.LocalSteamId, user);
        return user;
    }

    public SteamPlatform CreatePlatform(string personaName)
    {
        return new SteamPlatform(AddUser(personaName), SteamSettings.SpacewarAppId);
    }

    public static FakeSteamBackend UserOf(SteamPlatform platform)
    {
        return (FakeSteamBackend)platform.Backend;
    }

    public FakeSteamLobby CreateLobby(ulong ownerSteamId, SteamLobbyVisibility visibility, int maxMembers)
    {
        var lobby = new FakeSteamLobby(_nextLobbyId++, ownerSteamId, visibility, maxMembers);
        Lobbies.Add(lobby.Id, lobby);
        return lobby;
    }

    public uint NextHandle()
    {
        return _nextHandle++;
    }

    public void RemoveLobbyMember(FakeSteamLobby lobby, ulong steamId, ulong? newOwnerSteamId = null)
    {
        lobby.Members.Remove(steamId);
        if (lobby.Members.Count == 0)
        {
            Lobbies.Remove(lobby.Id);
            return;
        }

        // Steam hands a departed owner's lobby to someone still in it
        if (lobby.OwnerSteamId == steamId)
        {
            lobby.OwnerSteamId = newOwnerSteamId ?? lobby.Members[0];
        }
    }

    // a user whose Steam vanished: peers see their connections fail and the lobbies drop the user
    public void Crash(FakeSteamBackend user, ulong? newOwnerSteamId = null)
    {
        user.MarkCrashed();
        foreach (var lobby in Lobbies.Values.ToList())
        {
            if (lobby.Members.Contains(user.LocalSteamId))
            {
                RemoveLobbyMember(lobby, user.LocalSteamId, newOwnerSteamId);
            }
        }
    }

    public void Deliver(FakeSteamConnection target, byte[] frame, bool reliable)
    {
        if (!reliable && HoldUnreliable)
        {
            _heldUnreliable.Add((target, frame));
            return;
        }

        target.Inbox.Enqueue(frame);
    }

    public void ReleaseHeldUnreliableInReverse()
    {
        for (var index = _heldUnreliable.Count - 1; index >= 0; index--)
        {
            var (target, frame) = _heldUnreliable[index];
            target.Inbox.Enqueue(frame);
        }

        _heldUnreliable.Clear();
    }
}

internal sealed class FakeSteamLobby
{
    public FakeSteamLobby(ulong id, ulong ownerSteamId, SteamLobbyVisibility visibility, int maxMembers)
    {
        Id = id;
        OwnerSteamId = ownerSteamId;
        Visibility = visibility;
        MaxMembers = maxMembers;
        Members.Add(ownerSteamId);
    }

    public ulong Id { get; }

    public ulong OwnerSteamId { get; set; }

    public SteamLobbyVisibility Visibility { get; }

    public int MaxMembers { get; }

    public List<ulong> Members { get; } = new();

    public Dictionary<string, string> Data { get; } = new();
}

// one end of a fake P2P connection, owned by the user holding the handle
internal sealed class FakeSteamConnection
{
    public FakeSteamConnection(uint handle, FakeSteamBackend owner, ulong remoteSteamId, uint listenSocket)
    {
        Handle = handle;
        Owner = owner;
        RemoteSteamId = remoteSteamId;
        ListenSocket = listenSocket;
    }

    public uint Handle { get; }

    public FakeSteamBackend Owner { get; }

    public ulong RemoteSteamId { get; }

    public uint ListenSocket { get; }

    public FakeSteamConnection? Peer { get; set; }

    public bool IsConnected { get; set; }

    public bool IsClosed { get; set; }

    public Queue<byte[]> Inbox { get; } = new();
}
