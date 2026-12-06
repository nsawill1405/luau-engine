namespace LuauEngine.Editor.Core.Models;

public sealed class SmartInsertOption
{
    public SmartInsertOption(string name, string kind, string category, string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        Name = name;
        Kind = kind;
        Category = category;
        Description = description;
    }

    public string Name { get; }

    public string Kind { get; }

    public string Category { get; }

    public string Description { get; }

    public SceneNodeKind IconKind
    {
        get
        {
            return Kind switch
            {
                "Mesh" => SceneNodeKind.Mesh,
                "Sprite" => SceneNodeKind.Sprite,
                "Camera" => SceneNodeKind.Camera,
                "DirectionalLight" => SceneNodeKind.DirectionalLight,
                "ScreenGui" => SceneNodeKind.ScreenGui,
                "Frame" => SceneNodeKind.GuiElement,
                "TextLabel" => SceneNodeKind.GuiElement,
                "TextButton" => SceneNodeKind.GuiElement,
                "ProgressBar" => SceneNodeKind.GuiElement,
                _ => SceneNodeKind.Empty
            };
        }
    }
}
