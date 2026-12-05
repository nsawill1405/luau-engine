namespace LuauEngine.Networking;

public sealed record MigrationMember(Guid MemberToken, int PeerId, string Address, int? MigrationPort)
{
    public bool CanBecomeHost => MigrationPort != null;
}
