namespace LuauEngine.Mcp.Views;

public sealed record SceneObjectView(string Id, string Name, string? ParentId, IReadOnlyList<ComponentView> Components);
