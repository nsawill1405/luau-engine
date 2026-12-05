namespace LuauEngine.Networking;

public sealed record MigrationMember(Guid MemberToken, int PeerId, NetworkEndpoint? Endpoint)
{
    public bool CanBecomeHost => Endpoint != null;
}
