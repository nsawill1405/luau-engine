using System.Diagnostics;
using LiteNetLib;

namespace LuauEngine.Networking;

public sealed partial class NetworkHost
{
    private readonly Dictionary<int, RecordedMember> _members = new();

    public NetworkMember? GetMember(int peerId)
    {
        if (!_peers.ContainsKey(peerId) || !_members.TryGetValue(peerId, out var member))
        {
            return null;
        }

        return new NetworkMember(member.MemberToken, GetMigrationEndpoint(member));
    }

    // liteNetLib members reach a successor by address or through the introducer so nothing needs preparing
    public void PrepareHandOver(MigrationPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
    }

    // sends one reliable payload to every peer and polls until each one acks it or the timeout runs out
    public void BroadcastAndFlush(byte[] payload, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (_manager == null || _peers.Count == 0)
        {
            return;
        }

        var deliveryMarker = new object();
        var unacknowledgedPeerIds = new HashSet<int>(_peers.Keys);
        void HandleDelivered(NetPeer peer, object userData)
        {
            if (ReferenceEquals(userData, deliveryMarker))
            {
                unacknowledgedPeerIds.Remove(peer.Id);
            }
        }

        _listener.DeliveryEvent += HandleDelivered;
        try
        {
            foreach (var (peerId, peer) in _peers)
            {
                var frame = CreateFrame(peerId, payload, SessionDeliveryKind.ReliableOrdered);
                peer.SendWithDeliveryEvent(frame, DeliveryMethod.ReliableOrdered, deliveryMarker);
            }

            var startedAt = Stopwatch.GetTimestamp();
            while (unacknowledgedPeerIds.Count > 0 && Stopwatch.GetElapsedTime(startedAt) < timeout)
            {
                _manager?.TriggerUpdate();
                _manager?.PollEvents();
                unacknowledgedPeerIds.IntersectWith(_peers.Keys);
                Thread.Sleep(1);
            }
        }
        finally
        {
            _listener.DeliveryEvent -= HandleDelivered;
        }
    }

    // test hook that drops the socket without telling peers so they see a timeout like a crashed host
    internal void StopWithoutNotifyingPeers()
    {
        var manager = _manager;
        _manager = null;
        manager?.Stop(false);
        Stop();
    }

    private void AcceptPlaintextRequest(ConnectionRequest request)
    {
        if (!MemberTokens.TryReadMembership(request.Data, out var memberToken, out var migrationPort))
        {
            request.Reject(new[] { (byte)NetworkDisconnectReasonByte.Rejected });
            return;
        }

        var peer = request.Accept();
        RecordMember(peer, memberToken, migrationPort);
    }

    private void RecordMember(NetPeer peer, Guid memberToken, int? migrationPort)
    {
        var address = peer.Address.ToString();
        _members[peer.Id] = new RecordedMember(memberToken, address, migrationPort);
    }

    // a session found through an introducer stays findable that way, so successors register there too
    private NetworkEndpoint? GetMigrationEndpoint(RecordedMember member)
    {
        if (member.MigrationPort is not { } port)
        {
            return null;
        }

        if (_introducerHost != null)
        {
            return NetworkEndpoint.Introducer(_introducerHost, _introducerPort);
        }

        return NetworkEndpoint.Direct(member.Address, port);
    }

    private sealed record RecordedMember(Guid MemberToken, string Address, int? MigrationPort);
}
