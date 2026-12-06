using System.Diagnostics;
using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed partial class TransformReplicationHost
{
    private static readonly TimeSpan LeaveFlushTimeout = TimeSpan.FromSeconds(1);

    private readonly List<int> _joinOrder = new();
    private readonly HashSet<uint> _hostNetworkIds = new();
    private readonly Dictionary<Guid, HashSet<uint>> _pendingMemberEntities = new();
    private Guid _sessionId = MemberTokens.Generate();
    private uint _planGeneration;
    private long _resumedAt;
    private TimeSpan _reconnectWindow;

    public Guid SessionId => _sessionId;

    public IReadOnlyCollection<uint> HostNetworkIds => _hostNetworkIds;

    public int PendingMemberCount => _pendingMemberEntities.Count;

    private IReadOnlySet<uint> ReservedNetworkIds
    {
        get
        {
            var reservedNetworkIds = new HashSet<uint>(_hostNetworkIds);
            foreach (var networkIds in _pendingMemberEntities.Values)
            {
                reservedNetworkIds.UnionWith(networkIds);
            }

            return reservedNetworkIds;
        }
    }

    public void ResumeFrom(EcsWorld world, HostMigrationState migrationState)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(migrationState);
        if (_world != null)
        {
            throw new InvalidOperationException("A scene is already bound to this replication host.");
        }

        var plan = migrationState.Plan;
        _world = world;
        _destroyedSceneObjects.Clear();
        _destroyedSceneObjects.AddRange(migrationState.Manifest.DestroyedSceneObjects);
        _sessionId = plan.SessionId;
        _planGeneration = plan.Generation;

        // spawns after the last plan bumped the id without a new plan so the world decides too
        var nextFreeNetworkId = HighestNetworkId(world) + 1;
        _nextNetworkId = Math.Max(plan.NextNetworkId, nextFreeNetworkId);
        ReserveOwnedEntities(world, plan, migrationState.HostMemberToken);
        _resumedAt = _timeProvider.GetTimestamp();
        _reconnectWindow = migrationState.ReconnectWindow;
        AssignNetworkIds(world);
        NetworkOwnership.AssignAvailableEntities(world, _host.PeerIds, ReservedNetworkIds);
        BroadcastManifest(world);
    }

    public void LeaveWithMigration()
    {
        if (!_host.IsRunning)
        {
            throw new InvalidOperationException("The network host is not running.");
        }

        var plan = BroadcastMigrationPlan();
        _host.PrepareHandOver(plan);
        _host.BroadcastAndFlush(MigrationMessages.WriteHostLeaving(), LeaveFlushTimeout);
        _host.Stop();
    }

    // members that never came back lose their reservation so the normal assignment rules take over
    public void ExpireMigrationReservations()
    {
        if (_world == null || _pendingMemberEntities.Count == 0)
        {
            return;
        }

        if (_timeProvider.GetElapsedTime(_resumedAt) < _reconnectWindow)
        {
            return;
        }

        _pendingMemberEntities.Clear();
        NetworkOwnership.AssignAvailableEntities(_world, _host.PeerIds, ReservedNetworkIds);
        BroadcastManifest(_world);
    }

    private void TrackJoinedPeer(int peerId)
    {
        // transport peer ids get reused so a returning id moves to the back of the join order
        _joinOrder.Remove(peerId);
        _joinOrder.Add(peerId);
        BroadcastMigrationPlan();
    }

    private void TrackDepartedPeer(int peerId)
    {
        _joinOrder.Remove(peerId);
        BroadcastMigrationPlan();
    }

    private MigrationPlan BroadcastMigrationPlan()
    {
        _planGeneration++;
        var members = new List<MigrationMember>();
        foreach (var peerId in _joinOrder)
        {
            var member = _host.GetMember(peerId);
            if (member == null)
            {
                continue;
            }

            members.Add(new MigrationMember(member.MemberToken, peerId, member.MigrationEndpoint));
        }

        var plan = new MigrationPlan(_sessionId, _planGeneration, _nextNetworkId, members);
        _host.Broadcast(MigrationMessages.WriteMigrationPlan(plan));
        return plan;
    }

    private void ReserveOwnedEntities(EcsWorld world, MigrationPlan plan, Guid hostMemberToken)
    {
        var tokensByPeerId = new Dictionary<int, Guid>();
        foreach (var member in plan.Members)
        {
            tokensByPeerId[member.PeerId] = member.MemberToken;
        }

        foreach (var (_, identity) in world.Query<NetworkIdentityComponent>())
        {
            // old peer ids mean nothing on this host and could collide with new ones
            var oldOwnerPeerId = identity.OwnerPeerId;
            identity.OwnerPeerId = null;
            if (oldOwnerPeerId == null || !tokensByPeerId.TryGetValue(oldOwnerPeerId.Value, out var memberToken))
            {
                continue;
            }

            var networkId = identity.NetworkId.Value;
            if (memberToken == hostMemberToken)
            {
                _hostNetworkIds.Add(networkId);
                continue;
            }

            if (!_pendingMemberEntities.TryGetValue(memberToken, out var networkIds))
            {
                networkIds = new HashSet<uint>();
                _pendingMemberEntities.Add(memberToken, networkIds);
            }

            networkIds.Add(networkId);
        }
    }

    private void RestoreMemberOwnership(EcsWorld world, int peerId)
    {
        var member = _host.GetMember(peerId);
        if (member == null || !_pendingMemberEntities.Remove(member.MemberToken, out var networkIds))
        {
            return;
        }

        foreach (var (_, identity) in world.Query<NetworkIdentityComponent>())
        {
            if (identity.OwnerPeerId == null && networkIds.Contains(identity.NetworkId.Value))
            {
                identity.OwnerPeerId = peerId;
            }
        }
    }

    private static uint HighestNetworkId(EcsWorld world)
    {
        uint highestNetworkId = 0;
        foreach (var (_, identity) in world.Query<NetworkIdentityComponent>())
        {
            highestNetworkId = Math.Max(highestNetworkId, identity.NetworkId.Value);
        }

        return highestNetworkId;
    }
}
