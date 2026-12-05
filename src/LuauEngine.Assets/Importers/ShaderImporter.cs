namespace LuauEngine.Assets.Importers;

// .shader files hold two sections introduced by '#vertex' and '#fragment' marker lines;
// each section is author glsl with a shader_main() entry the renderer wraps with engine decls
internal static class ShaderImporter
{
    internal static ShaderData Import(string path)
    {
        string text = File.ReadAllText(path);
        string? vertex = Section(text, "vertex");
        string? fragment = Section(text, "fragment");
        if (vertex is null || fragment is null)
        {
            throw new AssetImportException(
                "Shader '" + path + "' needs a '#vertex' line and a '#fragment' line, each followed by glsl.");
        }

        if (!vertex.Contains("shader_main"))
        {
            throw new AssetImportException("Shader '" + path + "' has no shader_main in its #vertex section.");
        }

        if (!fragment.Contains("shader_main"))
        {
            throw new AssetImportException("Shader '" + path + "' has no shader_main in its #fragment section.");
        }

        return new ShaderData(vertex, fragment);
    }

    private static string? Section(string text, string name)
    {
        string marker = "#" + name;
        string[] lines = text.Replace("\r\n", "\n").Split('\n');
        int start = -1;
        for (int index = 0; index < lines.Length; index++)
        {
            if (lines[index].Trim() == marker)
            {
                start = index;
                break;
            }
        }

        if (start < 0)
        {
            return null;
        }

        int end = lines.Length;
        for (int index = start + 1; index < lines.Length; index++)
        {
            string trimmed = lines[index].Trim();
            if (trimmed == "#vertex" || trimmed == "#fragment")
            {
                end = index;
                break;
            }
        }

        return string.Join('\n', lines[(start + 1)..end]).Trim();
    }
}
