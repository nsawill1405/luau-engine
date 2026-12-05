namespace LuauEngine.Networking;

// what a host transport knows about one session member; a null endpoint means it cannot take over
public sealed record NetworkMember(Guid MemberToken, NetworkEndpoint? MigrationEndpoint);
