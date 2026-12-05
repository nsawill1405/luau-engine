namespace LuauEngine.Editor.Core.Services;

public interface IExternalEditorLauncher
{
    ExternalEditorLaunchResult OpenCodeFile(string fullPath, string? projectRoot, string preferredEditorId);

    ExternalEditorLaunchResult OpenWithSystemDefault(string fullPath);

    ExternalEditorLaunchResult RevealInFileManager(string fullPath);

    IReadOnlyList<ExternalEditorOption> GetAvailableEditors();

    string LoadSavedEditorId();

    void SaveEditorId(string editorId);
}
