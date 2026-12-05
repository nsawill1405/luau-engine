namespace LuauEngine.Networking;

public sealed record MigrationPlan(
    Guid SessionId,
    uint Generation,
    uint NextNetworkId,
    IReadOnlyList<MigrationMember> Members)
{
    // members are already in join order so the eligible ones are the successor order
    public IReadOnlyList<MigrationMember> Successors => Members.Where(member => member.CanBecomeHost).ToList();
}
