namespace LuauEngine.Editor.Core.Models;

public sealed class SceneNodeEditingEventArgs : EventArgs
{
    public SceneNodeEditingEventArgs(SceneNodeEditKind kind, string propertyName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        Kind = kind;
        PropertyName = propertyName;
    }

    public SceneNodeEditKind Kind { get; }

    public string PropertyName { get; }
}
