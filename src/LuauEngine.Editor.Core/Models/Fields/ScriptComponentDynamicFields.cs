using LuauEngine.Scene;
using SceneVector3 = LuauEngine.Scene.Vector3;

namespace LuauEngine.Editor.Core.Models;

// editable inspector fields for a script component's `@field` declarations;
// values live in ScriptComponent.Properties and fall back to the declared defaults
public static class ScriptComponentDynamicFields
{
    public static List<ComponentField> BuildFields(
        ScriptComponent script,
        IReadOnlyList<ScriptPropertyDefinition> definitions)
    {
        var fields = new List<ComponentField>();
        foreach (ScriptPropertyDefinition definition in definitions)
        {
            fields.Add(BuildField(script, definition));
        }

        return fields;
    }

    private static ComponentField BuildField(ScriptComponent script, ScriptPropertyDefinition definition)
    {
        string propertyName = "properties." + definition.Name;
        return definition.Kind switch
        {
            ScriptFieldKind.Number => ComponentField.Number(
                propertyName,
                definition.Name,
                () => ReadValue(script, definition).NumberValue,
                value => script.Properties[definition.Name] = ScriptFieldValue.FromNumber(value)),
            ScriptFieldKind.Boolean => ComponentField.Boolean(
                propertyName,
                definition.Name,
                () => ReadValue(script, definition).BooleanValue,
                value => script.Properties[definition.Name] = ScriptFieldValue.FromBoolean(value)),
            ScriptFieldKind.String => ComponentField.Text(
                propertyName,
                definition.Name,
                () => ReadValue(script, definition).StringValue,
                value => script.Properties[definition.Name] = ScriptFieldValue.FromString(value)),
            ScriptFieldKind.Vector3 => ComponentField.Vector3(
                propertyName,
                definition.Name,
                () => ReadValue(script, definition).VectorValue,
                value => script.Properties[definition.Name] = ScriptFieldValue.FromVector3(value)),
            _ => throw new InvalidOperationException($"Unknown script field kind '{definition.Kind}'.")
        };
    }

    private static ScriptFieldValue ReadValue(ScriptComponent script, ScriptPropertyDefinition definition)
    {
        if (script.Properties.TryGetValue(definition.Name, out ScriptFieldValue? value) &&
            value is not null &&
            value.Kind == definition.Kind)
        {
            return value;
        }

        return definition.DefaultValue;
    }
}
