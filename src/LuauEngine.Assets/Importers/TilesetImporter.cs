using System.Text.Json;

namespace LuauEngine.Assets.Importers;

internal static class TilesetImporter
{
    private static readonly string[] RequiredFields =
    {
        "formatVersion",
        "texture",
        "tileWidth",
        "tileHeight",
        "spacing",
        "margin"
    };

    internal static TilesetData Import(string path)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(File.ReadAllText(path));
        }
        catch (JsonException exception)
        {
            throw new AssetImportException("Tileset '" + path + "' is invalid JSON: " + exception.Message, exception);
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw Error(path, "must contain a JSON object.");
            }

            foreach (JsonProperty property in root.EnumerateObject())
            {
                if (!RequiredFields.Contains(property.Name))
                {
                    throw Error(path, "has unknown field '" + property.Name + "'.");
                }
            }

            foreach (string field in RequiredFields)
            {
                if (!root.TryGetProperty(field, out _))
                {
                    throw Error(path, "is missing '" + field + "'.");
                }
            }

            int version = ReadInt(root, "formatVersion", path);
            if (version != 1)
            {
                throw Error(path, "has an unsupported format version.");
            }

            AssetId? texture = ReadTexture(root.GetProperty("texture"), path);
            int tileWidth = ReadInt(root, "tileWidth", path);
            int tileHeight = ReadInt(root, "tileHeight", path);
            int spacing = ReadInt(root, "spacing", path);
            int margin = ReadInt(root, "margin", path);
            if (tileWidth <= 0 || tileHeight <= 0)
            {
                throw Error(path, "tileWidth and tileHeight must be positive.");
            }

            if (spacing < 0 || margin < 0)
            {
                throw Error(path, "spacing and margin cannot be negative.");
            }

            return new TilesetData(texture, tileWidth, tileHeight, spacing, margin);
        }
    }

    private static AssetId? ReadTexture(JsonElement element, string path)
    {
        if (element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        string? text = element.ValueKind == JsonValueKind.String ? element.GetString() : null;
        if (string.IsNullOrWhiteSpace(text) ||
            !Guid.TryParseExact(text, "D", out Guid guid) ||
            guid == Guid.Empty)
        {
            throw Error(path, "texture must be null or a non-empty GUID in D format.");
        }

        return new AssetId(guid);
    }

    private static int ReadInt(JsonElement root, string propertyName, string path)
    {
        JsonElement element = root.GetProperty(propertyName);
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt32(out int value))
        {
            throw Error(path, propertyName + " must be an integer.");
        }

        return value;
    }

    private static AssetImportException Error(string path, string message)
    {
        return new AssetImportException("Tileset '" + path + "' " + message);
    }
}
