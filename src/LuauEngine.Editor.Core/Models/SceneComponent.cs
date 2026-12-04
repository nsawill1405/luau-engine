namespace LuauEngine.Editor.Core.Models;

public sealed class SceneComponent
{
    public SceneComponent(string name, string category)
    {
        Name = name;
        Category = category;
    }

    public string Name { get; }

    public string Category { get; }
}
