namespace LuauEngine.Editor.Core.Services;

public sealed record SceneHistoryEntry(string Label, string SceneJson, Guid? SelectedObjectId, string? CoalesceKey);
