namespace LuauEngine.Editor.Core.Models;

public sealed class PropertyEditingEventArgs : EventArgs
{
    public PropertyEditingEventArgs(string propertyName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        PropertyName = propertyName;
    }

    public string PropertyName { get; }
}
