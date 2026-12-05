namespace LuauEngine.Assets.Importers;

// .post files are the fragment body of one fullscreen effect with a shader_main() entry;
// the renderer wraps it with the fullscreen decls and the scene texture binding
internal static class PostEffectImporter
{
    internal static PostEffectData Import(string path)
    {
        string text = File.ReadAllText(path).Trim();
        if (text.Length == 0)
        {
            throw new AssetImportException("Post effect '" + path + "' is empty.");
        }

        if (!text.Contains("shader_main"))
        {
            throw new AssetImportException("Post effect '" + path + "' has no shader_main entry point.");
        }

        return new PostEffectData(text);
    }
}
