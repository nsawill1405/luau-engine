using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Metadata;
using LuauEngine.Editor.Core.ViewModels;

namespace LuauEngine.Editor.Views;

// picks the inspector editor template keyed by the field kind's name, e.g. "Number" or "Vector3"
public sealed class ComponentFieldTemplateSelector : IDataTemplate
{
    [Content]
    public Dictionary<string, IDataTemplate> Templates { get; } = new();

    public bool Match(object? data)
    {
        return data is ComponentFieldViewModel;
    }

    public Control? Build(object? param)
    {
        if (param is not ComponentFieldViewModel field)
        {
            return null;
        }

        string key = field.Kind.ToString();
        if (!Templates.TryGetValue(key, out IDataTemplate? template))
        {
            throw new InvalidOperationException("No inspector template for field kind " + key + ".");
        }

        return template.Build(param);
    }
}
