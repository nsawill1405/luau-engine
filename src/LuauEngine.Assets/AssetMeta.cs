using System.Text.Json;

namespace LuauEngine.Assets;

internal sealed record AssetMeta(AssetId Id, AssetType Type)
{
    internal const int FormatVersion = 1;

    internal static AssetMeta Read(string path, string json)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            throw new AssetMetaException("Asset meta '" + path + "' is invalid JSON: " + exception.Message);
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new AssetMetaException("Asset meta '" + path + "' must contain a JSON object.");
            }

            HashSet<string> names = root.EnumerateObject().Select(property => property.Name).ToHashSet();
            string[] requiredNames = { "formatVersion", "id", "importer" };
            foreach (string requiredName in requiredNames)
            {
                if (!names.Contains(requiredName))
                {
                    throw new AssetMetaException("Asset meta '" + path + "' is missing '" + requiredName + "'.");
                }
            }

            foreach (string name in names)
            {
                if (!requiredNames.Contains(name))
                {
                    throw new AssetMetaException("Asset meta '" + path + "' has unknown field '" + name + "'.");
                }
            }

            JsonElement versionElement = root.GetProperty("formatVersion");
            if (versionElement.ValueKind != JsonValueKind.Number ||
                !versionElement.TryGetInt32(out int formatVersion) ||
                formatVersion != FormatVersion)
            {
                throw new AssetMetaException("Asset meta '" + path + "' has an unsupported format version.");
            }

            JsonElement idElement = root.GetProperty("id");
            string? idText = idElement.ValueKind == JsonValueKind.String ? idElement.GetString() : null;
            if (string.IsNullOrWhiteSpace(idText) ||
                !Guid.TryParseExact(idText, "D", out Guid guid) ||
                guid == Guid.Empty)
            {
                throw new AssetMetaException("Asset meta '" + path + "' has an empty or invalid id.");
            }

            JsonElement importerElement = root.GetProperty("importer");
            string? importer = importerElement.ValueKind == JsonValueKind.String ? importerElement.GetString() : null;
            if (string.IsNullOrWhiteSpace(importer) || !AssetTypes.TryFromImporterName(importer, out AssetType type))
            {
                throw new AssetMetaException("Asset meta '" + path + "' has unknown importer '" + importer + "'.");
            }

            return new AssetMeta(new AssetId(guid), type);
        }
    }

    internal static string Write(AssetId id, AssetType type)
    {
        return "{\n" +
            "  \"formatVersion\": 1,\n" +
            "  \"id\": \"" + id + "\",\n" +
            "  \"importer\": \"" + AssetTypes.ToImporterName(type) + "\"\n" +
            "}\n";
    }
}
