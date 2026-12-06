namespace LuauEngine.Editor.Core.Services;

public static class AssetFileTemplates
{
    public const string DefaultScriptContent =
        "local script_component = {}\n\n" +
        "function script_component:start()\n" +
        "end\n\n" +
        "function script_component:update(dt: number)\n" +
        "end\n\n" +
        "return script_component\n";

    public const string DefaultMaterialContent =
        "{\n" +
        "  \"formatVersion\": 1,\n" +
        "  \"baseColor\": \"#cccccc\",\n" +
        "  \"baseTexture\": null,\n" +
        "  \"roughness\": 0.5,\n" +
        "  \"metallic\": 0.0\n" +
        "}\n";

    public const string DefaultShaderContent =
        "#vertex\n" +
        "void shader_main()\n" +
        "{\n" +
        "    vec4 worldPosition = World * vec4(Position, 1.0);\n" +
        "    fsWorldPosition = worldPosition.xyz;\n" +
        "    fsWorldNormal = (NormalMatrix * vec4(Normal, 0.0)).xyz;\n" +
        "    fsTexCoord = TexCoord;\n" +
        "    gl_Position = Projection * View * worldPosition;\n" +
        "}\n\n" +
        "#fragment\n" +
        "void shader_main()\n" +
        "{\n" +
        "    OutColor = vec4(1.0, 1.0, 1.0, 1.0);\n" +
        "}\n";


    public static string DefaultInputMapContent
    {
        get
        {
            return LuauEngine.Runtime.InputMapSerializer.DefaultJson();
        }
    }

    public const string DefaultTilesetContent =
        "{\n" +
        "  \"formatVersion\": 1,\n" +
        "  \"texture\": null,\n" +
        "  \"tileWidth\": 16,\n" +
        "  \"tileHeight\": 16,\n" +
        "  \"spacing\": 0,\n" +
        "  \"margin\": 0\n" +
        "}\n";

    public const string DefaultSpriteAnimationContent =
        "{\n" +
        "  \"formatVersion\": 1,\n" +
        "  \"texture\": null,\n" +
        "  \"frameWidth\": 16,\n" +
        "  \"frameHeight\": 16,\n" +
        "  \"spacing\": 0,\n" +
        "  \"margin\": 0,\n" +
        "  \"clips\": [\n" +
        "    { \"name\": \"idle\", \"frames\": [0], \"framesPerSecond\": 4, \"loop\": true }\n" +
        "  ]\n" +
        "}\n";

    public const string DefaultPostEffectContent =
        "void shader_main()\n" +
        "{\n" +
        "    vec4 color = scene_color(fsUv);\n" +
        "    OutColor = color;\n" +
        "}\n";

    public static string CreateUniqueFolder(string parentDirectory, string baseName = "NewFolder")
    {
        string candidate = Path.Combine(parentDirectory, baseName);
        int suffix = 2;
        while (Directory.Exists(candidate) || File.Exists(candidate))
        {
            candidate = Path.Combine(parentDirectory, baseName + "_" + suffix);
            suffix += 1;
        }

        Directory.CreateDirectory(candidate);
        return candidate;
    }

    public static string CreateUniqueFile(
        string parentDirectory,
        string baseName,
        string extension,
        string content)
    {
        Directory.CreateDirectory(parentDirectory);
        string candidate = Path.Combine(parentDirectory, baseName + extension);
        int suffix = 2;
        while (File.Exists(candidate) || Directory.Exists(candidate))
        {
            candidate = Path.Combine(parentDirectory, baseName + "_" + suffix + extension);
            suffix += 1;
        }

        File.WriteAllText(candidate, content);
        return candidate;
    }
}
