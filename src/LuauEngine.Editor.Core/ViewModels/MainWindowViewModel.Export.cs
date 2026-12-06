using LuauEngine.Editor.Core.Services;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    public string? AssetProjectRootPath => assetProjectRoot;

    // packs the open project into a double-clickable macOS bundle; null when there is nothing to export
    public MacOsExportResult? ExportMacOsApp(string outputDirectory, string? appName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        if (assetProjectRoot is null || scenePath is null)
        {
            LogError("Export failed: open a scene inside a project with an assets folder first.");
            return null;
        }

        string entrySceneRelativePath = Path.GetRelativePath(assetProjectRoot, scenePath);
        string resolvedAppName = string.IsNullOrWhiteSpace(appName)
            ? new DirectoryInfo(assetProjectRoot).Name
            : appName;
        MacOsExportOptions options = new(
            assetProjectRoot,
            entrySceneRelativePath,
            outputDirectory,
            resolvedAppName);
        try
        {
            MacOsExportResult result = MacOsAppExporter.Export(options);
            LogInfo(
                "Exported " + result.AppBundlePath + " (" + result.CopiedAssetFiles + " asset files, "
                + result.CopiedRuntimeFiles + " runtime files).");
            return result;
        }
        catch (InvalidOperationException exception)
        {
            LogError("Export failed: " + exception.Message);
            return null;
        }
    }
}
