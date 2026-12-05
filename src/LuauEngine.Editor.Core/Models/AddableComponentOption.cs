using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.Models;

public sealed record ComponentDescriptor(
    string Id,
    string Name,
    string Category,
    string Description,
    Type ComponentType,
    Func<EngineComponent> CreateComponent);

public sealed class AddableComponentOption
{
    public AddableComponentOption(
        ComponentDescriptor descriptor,
        bool isAvailable,
        string statusText)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        Descriptor = descriptor;
        IsAvailable = isAvailable;
        StatusText = statusText;
    }

    public ComponentDescriptor Descriptor { get; }

    public string Id => Descriptor.Id;

    public string Name => Descriptor.Name;

    public string Category => Descriptor.Category;

    public string Description => Descriptor.Description;

    public bool IsAvailable { get; }

    public string StatusText { get; }

    public bool HasStatusText => !string.IsNullOrEmpty(StatusText);
}
