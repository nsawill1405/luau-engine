namespace LuauEngine.Assets;

// finds and refreshes the asset project a scene file belongs to; shared by the offline render and run tools
public static class AssetProjectLoader
{
    // a null projectRoot means search upward from the scene file for a folder with an assets/ directory
    public static string? ResolveRoot(string? projectRoot, string scenePath)
    {
        if (projectRoot is null)
        {
            return AssetDatabase.FindProjectRoot(scenePath);
        }

        string fullRoot = Path.GetFullPath(projectRoot);
        if (!Directory.Exists(Path.Combine(fullRoot, "assets")))
        {
            throw new DirectoryNotFoundException("Project root '" + fullRoot + "' has no assets/ directory.");
        }

        return fullRoot;
    }

    // refresh problems become warnings so a scene with one broken asset still loads with placeholders
    public static AssetDatabase? Open(string? projectRoot, List<string> warnings)
    {
        ArgumentNullException.ThrowIfNull(warnings);
        if (projectRoot is null)
        {
            warnings.Add("No asset project was found; asset references fall back to placeholders.");
            return null;
        }

        AssetDatabase assets = new(projectRoot);
        AssetRefreshResult refresh = assets.Refresh();
        foreach (AssetRefreshError error in refresh.Errors)
        {
            warnings.Add("Asset error in " + error.RelativePath + ": " + error.Message);
        }

        return assets;
    }
}
