using System.Text.Json;

namespace LuauEngine.Assets.Importers;

internal static class MaterialImporter
{
    private static readonly string[] RequiredFields =
    {
        "formatVersion",
        "baseColor",
        "baseTexture",
        "roughness",
        "metallic"
    };

    private static readonly string[] OptionalFields =
    {
        "shader"
    };

    internal static MaterialData Import(string path)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(File.ReadAllText(path));
        }
        catch (JsonException exception)
        {
            throw new AssetImportException("Material '" + path + "' is invalid JSON: " + exception.Message, exception);
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw Error(path, "must contain a JSON object.");
            }

            HashSet<string> names = root.EnumerateObject().Select(property => property.Name).ToHashSet();
            foreach (string requiredField in RequiredFields)
            {
                if (!names.Contains(requiredField))
                {
                    throw Error(path, "is missing '" + requiredField + "'.");
                }
            }

            foreach (string name in names)
            {
                if (!RequiredFields.Contains(name) && !OptionalFields.Contains(name))
                {
                    throw Error(path, "has unknown field '" + name + "'.");
                }
            }

            JsonElement versionElement = root.GetProperty("formatVersion");
            if (versionElement.ValueKind != JsonValueKind.Number ||
                !versionElement.TryGetInt32(out int formatVersion) ||
                formatVersion != 1)
            {
                throw Error(path, "has an unsupported format version.");
            }

            JsonElement colorElement = root.GetProperty("baseColor");
            string? baseColor = colorElement.ValueKind == JsonValueKind.String ? colorElement.GetString() : null;
            if (!IsHexColor(baseColor))
            {
                throw Error(path, "baseColor must use #RRGGBB.");
            }

            AssetId? baseTexture = null;
            JsonElement textureElement = root.GetProperty("baseTexture");
            if (textureElement.ValueKind != JsonValueKind.Null)
            {
                string? textureText = textureElement.ValueKind == JsonValueKind.String
                    ? textureElement.GetString()
                    : null;
                if (string.IsNullOrWhiteSpace(textureText) ||
                    !Guid.TryParseExact(textureText, "D", out Guid textureGuid) ||
                    textureGuid == Guid.Empty)
                {
                    throw Error(path, "baseTexture must be null or a non-empty GUID in D format.");
                }

                baseTexture = new AssetId(textureGuid);
            }

            double roughness = ReadUnitInterval(root, "roughness", path);
            double metallic = ReadUnitInterval(root, "metallic", path);
            AssetId? shader = ReadOptionalAssetId(root, "shader", path);
            return new MaterialData(baseColor!, baseTexture, roughness, metallic, shader);
        }
    }

    private static AssetId? ReadOptionalAssetId(JsonElement root, string propertyName, string path)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement element) || element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        string? text = element.ValueKind == JsonValueKind.String ? element.GetString() : null;
        if (string.IsNullOrWhiteSpace(text) ||
            !Guid.TryParseExact(text, "D", out Guid guid) ||
            guid == Guid.Empty)
        {
            throw Error(path, propertyName + " must be null or a non-empty GUID in D format.");
        }

        return new AssetId(guid);
    }

    private static double ReadUnitInterval(JsonElement root, string propertyName, string path)
    {
        JsonElement element = root.GetProperty(propertyName);
        if (element.ValueKind != JsonValueKind.Number ||
            !element.TryGetDouble(out double value) ||
            !double.IsFinite(value) ||
            value < 0.0 ||
            value > 1.0)
        {
            throw Error(path, propertyName + " must be a number from 0 to 1.");
        }

        return value;
    }

    private static bool IsHexColor(string? value)
    {
        if (value is null || value.Length != 7 || value[0] != '#')
        {
            return false;
        }

        for (int index = 1; index < value.Length; index++)
        {
            char digit = value[index];
            bool isHex = digit is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F';
            if (!isHex)
            {
                return false;
            }
        }

        return true;
    }

    private static AssetImportException Error(string path, string message)
    {
        return new AssetImportException("Material '" + path + "' " + message);
    }
}
