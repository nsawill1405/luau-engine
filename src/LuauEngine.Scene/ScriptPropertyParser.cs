using System.Globalization;

namespace LuauEngine.Scene;

public sealed record ScriptPropertyDefinition(string Name, ScriptFieldKind Kind, ScriptFieldValue DefaultValue);

// reads `-- @field name: type = default` declarations out of luau source comments
public static class ScriptPropertyParser
{
    public static IReadOnlyList<ScriptPropertyDefinition> Parse(string sourceText)
    {
        ArgumentNullException.ThrowIfNull(sourceText);
        var definitions = new List<ScriptPropertyDefinition>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string rawLine in sourceText.Split('\n'))
        {
            string line = rawLine.Trim();
            if (!line.StartsWith("--", StringComparison.Ordinal))
            {
                continue;
            }

            string comment = line[2..].Trim();
            if (!comment.StartsWith("@field", StringComparison.Ordinal))
            {
                continue;
            }

            string body = comment["@field".Length..].Trim();
            ScriptPropertyDefinition? definition = ParseBody(body);
            if (definition is not null && seen.Add(definition.Name))
            {
                definitions.Add(definition);
            }
        }

        return definitions;
    }

    private static ScriptPropertyDefinition? ParseBody(string body)
    {
        int colon = body.IndexOf(':', StringComparison.Ordinal);
        if (colon <= 0)
        {
            return null;
        }

        string name = body[..colon].Trim();
        if (!IsIdentifier(name))
        {
            return null;
        }

        string rest = body[(colon + 1)..].Trim();
        string typeText = rest;
        string? defaultText = null;
        int equals = rest.IndexOf('=', StringComparison.Ordinal);
        if (equals >= 0)
        {
            typeText = rest[..equals].Trim();
            defaultText = rest[(equals + 1)..].Trim();
        }

        string normalized = typeText.ToLowerInvariant();
        return normalized switch
        {
            "number" => new ScriptPropertyDefinition(
                name, ScriptFieldKind.Number, ParseNumber(defaultText)),
            "boolean" or "bool" => new ScriptPropertyDefinition(
                name, ScriptFieldKind.Boolean, ParseBoolean(defaultText)),
            "string" => new ScriptPropertyDefinition(
                name, ScriptFieldKind.String, ParseString(defaultText)),
            "vector3" or "vector" => new ScriptPropertyDefinition(
                name, ScriptFieldKind.Vector3, ParseVector(defaultText)),
            _ => null
        };
    }

    private static bool IsIdentifier(string name)
    {
        if (name.Length == 0 || !(char.IsLetter(name[0]) || name[0] == '_'))
        {
            return false;
        }

        foreach (char c in name)
        {
            if (!char.IsLetterOrDigit(c) && c != '_')
            {
                return false;
            }
        }

        return true;
    }

    private static ScriptFieldValue ParseNumber(string? text)
    {
        double value = 0.0;
        bool parsed = text is not null &&
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        if (parsed)
        {
            return ScriptFieldValue.FromNumber(value);
        }

        return ScriptFieldValue.FromNumber(0.0);
    }

    private static ScriptFieldValue ParseBoolean(string? text)
    {
        bool value = string.Equals(text, "true", StringComparison.OrdinalIgnoreCase);
        return ScriptFieldValue.FromBoolean(value);
    }

    private static ScriptFieldValue ParseString(string? text)
    {
        string value = text ?? string.Empty;
        bool doubleQuoted = value.Length >= 2 && value.StartsWith('"') && value.EndsWith('"');
        bool singleQuoted = value.Length >= 2 && value.StartsWith('\'') && value.EndsWith('\'');
        if (doubleQuoted || singleQuoted)
        {
            value = value[1..^1];
        }

        return ScriptFieldValue.FromString(value);
    }

    private static ScriptFieldValue ParseVector(string? text)
    {
        if (text is null)
        {
            return ScriptFieldValue.FromVector3(Vector3.Zero);
        }

        string trimmed = text.Trim();
        const string createPrefix = "vector.create(";
        if (trimmed.StartsWith(createPrefix, StringComparison.OrdinalIgnoreCase) && trimmed.EndsWith(')'))
        {
            trimmed = trimmed[createPrefix.Length..^1];
        }

        string[] parts = trimmed.Split(',');
        if (parts.Length != 3)
        {
            return ScriptFieldValue.FromVector3(Vector3.Zero);
        }

        var components = new double[3];
        for (int index = 0; index < 3; index++)
        {
            bool parsed = double.TryParse(
                parts[index].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double component);
            if (!parsed)
            {
                return ScriptFieldValue.FromVector3(Vector3.Zero);
            }

            components[index] = component;
        }

        return ScriptFieldValue.FromVector3(new Vector3(components[0], components[1], components[2]));
    }
}
