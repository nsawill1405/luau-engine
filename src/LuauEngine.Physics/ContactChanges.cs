namespace LuauEngine.Physics;

internal sealed record ContactChanges(IReadOnlyList<ContactPair> Began, IReadOnlyList<ContactPair> Ended);
