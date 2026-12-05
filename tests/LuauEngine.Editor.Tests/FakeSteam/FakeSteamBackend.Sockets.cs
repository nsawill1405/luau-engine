using LuauEngine.Networking.Steam;

namespace LuauEngine.Editor.Tests;

internal sealed partial class FakeSteamBackend
{
    public uint CreateListenSocket()
    {
        var listenSocket = _network.NextHandle();
        _listenSockets.Add(listenSocket);
        return listenSocket;
    }

    public void CloseListenSocket(uint listenSocket)
    {
        _listenSockets.Remove(listenSocket);
    }

    public uint ConnectP2P(ulong remoteSteamId)
    {
        var local = new FakeSteamConnection(_network.NextHandle(), this, remoteSteamId, 0);
        _connections.Add(local.Handle, local);
        var hasTarget = _network.Users.TryGetValue(remoteSteamId, out var target) && !target.IsCrashed;
        if (!hasTarget || target!._listenSockets.Count == 0)
        {
            // nobody listening looks like a route that never comes up
            QueueStatus(local, SteamConnectionState.ProblemDetected, 0);
            return local.Handle;
        }

        var targetListenSocket = target._listenSockets.First();
        var remote = new FakeSteamConnection(_network.NextHandle(), target, LocalSteamId, targetListenSocket);
        local.Peer = remote;
        remote.Peer = local;
        target._connections.Add(remote.Handle, remote);
        target.QueueStatus(remote, SteamConnectionState.Connecting, 0);
        return local.Handle;
    }

    public bool AcceptConnection(uint connection)
    {
        if (!_connections.TryGetValue(connection, out var local) || local.Peer is not { IsClosed: false } peer)
        {
            return false;
        }

        local.IsConnected = true;
        peer.IsConnected = true;
        QueueStatus(local, SteamConnectionState.Connected, 0);
        peer.Owner.QueueStatus(peer, SteamConnectionState.Connected, 0);
        return true;
    }

    public void CloseConnection(uint connection, int endReason, bool linger)
    {
        if (!_connections.Remove(connection, out var local))
        {
            return;
        }

        local.IsClosed = true;
        if (local.Peer is { IsClosed: false } peer)
        {
            peer.Owner.QueueStatus(peer, SteamConnectionState.ClosedByPeer, endReason);
        }
    }

    public bool SendMessage(uint connection, byte[] payload, bool reliable)
    {
        var canSend = _connections.TryGetValue(connection, out var local) &&
            local.IsConnected &&
            local.Peer is { IsClosed: false };
        if (!canSend)
        {
            return false;
        }

        _network.Deliver(local!.Peer!, payload.ToArray(), reliable);
        return true;
    }

    public IReadOnlyList<byte[]> ReceiveMessages(uint connection)
    {
        if (IsCrashed || !_connections.TryGetValue(connection, out var local))
        {
            return Array.Empty<byte[]>();
        }

        var messages = local.Inbox.ToList();
        local.Inbox.Clear();
        return messages;
    }

    public int? GetPingMs(uint connection)
    {
        var isConnected = _connections.TryGetValue(connection, out var local) && local.IsConnected;
        return isConnected ? FakePingMs : null;
    }
}
