using System.Text.Json;
using System.Text.Json.Nodes;
using LuauEngine.Assets;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.Services;

// writes luau-lsp type definitions, hover docs, snippets, .luaurc, and .vscode/settings.json inside
// a project root so opening any script in VS Code, Cursor, or Windsurf gives immediate autocomplete
public static class LuauWorkspaceConfigurator
{
    public const string TypeDefinitionsRelativePath = ".luau-engine/luau-engine.d.luau";
    public const string DocumentationRelativePath = ".luau-engine/luau-engine.docs.json";
    private const string LuauLspExtensionId = "JohnnyMorganz.luau-lsp";

    private static readonly JsonSerializerOptions IndentedJson = new()
    {
        WriteIndented = true
    };

    public static void EnsureWorkspaceConfigured(
        string projectRoot,
        SceneDocument? document = null,
        AssetDatabase? assets = null)
    {
        if (string.IsNullOrWhiteSpace(projectRoot) || !Directory.Exists(projectRoot))
        {
            return;
        }

        string fullRoot = Path.GetFullPath(projectRoot);
        WriteIfChanged(
            Path.Combine(fullRoot, ".luau-engine", "luau-engine.d.luau"),
            LuauEngineTypeDefinitions.Build(document, assets));
        WriteIfChanged(
            Path.Combine(fullRoot, ".luau-engine", "luau-engine.docs.json"),
            LuauEngineDocs.BuildJson());
        WriteIfChanged(
            Path.Combine(fullRoot, ".vscode", "luau-engine.code-snippets"),
            LuauEngineSnippets.CodeSnippetsJson + "\n");

        EnsureLuauRc(Path.Combine(fullRoot, ".luaurc"));
        MergeVsCodeSettings(Path.Combine(fullRoot, ".vscode", "settings.json"));
        MergeVsCodeExtensions(Path.Combine(fullRoot, ".vscode", "extensions.json"));
    }

    private static void EnsureLuauRc(string path)
    {
        if (File.Exists(path))
        {
            return;
        }

        const string defaultLuauRc =
            "{\n" +
            "  \"languageMode\": \"nonstrict\"\n" +
            "}\n";
        WriteIfChanged(path, defaultLuauRc);
    }

    private static void MergeVsCodeSettings(string settingsPath)
    {
        JsonObject root = ReadJsonObjectOrEmpty(settingsPath);
        root["luau-lsp.platform.type"] = "standard";
        root["luau-lsp.types.roblox"] = false;
        root["luau-lsp.sourcemap.enabled"] = false;
        root["luau-lsp.sourcemap.autogenerate"] = false;
        root["luau-lsp.completion.enabled"] = true;
        root["luau-lsp.completion.fillCallArguments"] = true;
        root["luau-lsp.completion.addParentheses"] = true;
        root["luau-lsp.hover.enabled"] = true;
        root["luau-lsp.signatureHelp.enabled"] = true;
        root["luau-lsp.inlayHints.parameterNames"] = "literals";
        root["luau-lsp.inlayHints.functionReturnTypes"] = true;

        JsonObject definitionFiles = root["luau-lsp.types.definitionFiles"] as JsonObject ?? new JsonObject();
        definitionFiles["@luau-engine"] = TypeDefinitionsRelativePath;
        root["luau-lsp.types.definitionFiles"] = definitionFiles;

        JsonArray documentationFiles = root["luau-lsp.types.documentationFiles"] as JsonArray ?? new JsonArray();
        EnsureArrayContains(documentationFiles, DocumentationRelativePath);
        root["luau-lsp.types.documentationFiles"] = documentationFiles;

        JsonObject associations = root["files.associations"] as JsonObject ?? new JsonObject();
        SetIfMissing(associations, "*.luau", "luau");
        SetIfMissing(associations, "*.shader", "glsl");
        SetIfMissing(associations, "*.post", "glsl");
        SetIfMissing(associations, "*.material", "json");
        SetIfMissing(associations, "*.scene", "json");
        SetIfMissing(associations, "*.prefab", "json");
        root["files.associations"] = associations;

        WriteIfChanged(settingsPath, root.ToJsonString(IndentedJson) + "\n");
    }

    private static void MergeVsCodeExtensions(string extensionsPath)
    {
        JsonObject root = ReadJsonObjectOrEmpty(extensionsPath);
        JsonArray recommendations = root["recommendations"] as JsonArray ?? new JsonArray();
        EnsureArrayContains(recommendations, LuauLspExtensionId);
        root["recommendations"] = recommendations;
        WriteIfChanged(extensionsPath, root.ToJsonString(IndentedJson) + "\n");
    }

    private static JsonObject ReadJsonObjectOrEmpty(string path)
    {
        if (!File.Exists(path))
        {
            return new JsonObject();
        }

        try
        {
            JsonNode? parsed = JsonNode.Parse(File.ReadAllText(path));
            return parsed as JsonObject ?? new JsonObject();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new JsonObject();
        }
    }

    private static void EnsureArrayContains(JsonArray array, string value)
    {
        foreach (JsonNode? item in array)
        {
            if (string.Equals(item?.GetValue<string>(), value, StringComparison.Ordinal))
            {
                return;
            }
        }

        array.Add(value);
    }

    private static void SetIfMissing(JsonObject target, string key, string value)
    {
        if (!target.ContainsKey(key))
        {
            target[key] = value;
        }
    }

    private static void WriteIfChanged(string path, string content)
    {
        try
        {
            string? directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            if (File.Exists(path) && string.Equals(File.ReadAllText(path), content, StringComparison.Ordinal))
            {
                return;
            }

            File.WriteAllText(path, content);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // non-fatal: read-only project directories still open normally
        }
    }
}
