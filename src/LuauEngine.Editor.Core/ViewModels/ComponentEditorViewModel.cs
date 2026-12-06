using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.ViewModels;

// one inspector card: the component header plus its editable fields
public sealed class ComponentEditorViewModel
{
    internal ComponentEditorViewModel(
        SceneNode node,
        SceneComponent component,
        IComponentFieldHost host,
        IEnumerable<ComponentField>? additionalFields = null)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(host);

        Component = component;
        List<ComponentFieldViewModel> fields = new();
        foreach (ComponentField field in ComponentFieldCatalog.For(component.Component))
        {
            fields.Add(new ComponentFieldViewModel(node, component, field, host));
        }

        if (additionalFields is not null)
        {
            foreach (ComponentField field in additionalFields)
            {
                fields.Add(new ComponentFieldViewModel(node, component, field, host));
            }
        }

        Fields = fields;
        CanRemove = !node.IsSceneRoot && component.Component is not TransformComponent;
    }

    public SceneComponent Component { get; }

    public string Name => Component.Name;

    public string Category => Component.Category;

    public IReadOnlyList<ComponentFieldViewModel> Fields { get; }

    public bool HasFields => Fields.Count > 0;

    public bool CanRemove { get; }

    public ComponentFieldViewModel FindField(string propertyName)
    {
        return Fields.First(field => field.Field.PropertyName == propertyName);
    }
}
