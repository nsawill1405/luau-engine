namespace LuauEngine.Networking;

internal sealed record NetworkMember(Guid MemberToken, string Address, int? MigrationPort);
