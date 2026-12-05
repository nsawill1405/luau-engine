using LuauEngine.Editor.Core.Services;

namespace LuauEngine.Editor.Tests;

internal sealed class FakeExternalEditorLauncher : IExternalEditorLauncher
{
    public List<(string FullPath, string? ProjectRoot, string PreferredEditorId)> OpenedCodeFiles { get; } = new();

    public List<string> OpenedSystemFiles { get; } = new();

    public List<string> RevealedPaths { get; } = new();

    public string SavedEditorId { get; private set; } = ExternalEditorCatalog.AutoId;

    public bool ShouldSucceed { get; set; } = true;

    public string LaunchedWithName { get; set; } = "Cursor";

    public ExternalEditorLaunchResult OpenCodeFile(string fullPath, string? projectRoot, string preferredEditorId)
    {
        OpenedCodeFiles.Add((fullPath, projectRoot, preferredEditorId));
        if (!ShouldSucceed)
        {
            return new ExternalEditorLaunchResult(false, LaunchedWithName, "Mock launch failure.");
        }

        return new ExternalEditorLaunchResult(true, LaunchedWithName);
    }

    public ExternalEditorLaunchResult OpenWithSystemDefault(string fullPath)
    {
        OpenedSystemFiles.Add(fullPath);
        return new ExternalEditorLaunchResult(ShouldSucceed, "default application");
    }

    public ExternalEditorLaunchResult RevealInFileManager(string fullPath)
    {
        RevealedPaths.Add(fullPath);
        return new ExternalEditorLaunchResult(ShouldSucceed, "Finder");
    }

    public IReadOnlyList<ExternalEditorOption> GetAvailableEditors()
    {
        return
        [
            ExternalEditorCatalog.Auto,
            ExternalEditorCatalog.Cursor,
            ExternalEditorCatalog.VisualStudioCode,
            ExternalEditorCatalog.SystemDefault
        ];
    }

    public string LoadSavedEditorId()
    {
        return SavedEditorId;
    }

    public void SaveEditorId(string editorId)
    {
        SavedEditorId = editorId;
    }
}
