namespace LuauEngine.Editor.Core.Services;

public sealed record ExternalEditorOption(
    string Id,
    string DisplayName,
    string? MacAppName,
    string? CliCommand)
{
    public override string ToString()
    {
        return DisplayName;
    }
}

public sealed record ExternalEditorLaunchResult(
    bool Succeeded,
    string LaunchedWith,
    string? ErrorMessage = null);

public static class ExternalEditorCatalog
{
    public const string AutoId = "auto";
    public const string SystemDefaultId = "system";

    public static readonly ExternalEditorOption Auto = new(AutoId, "Auto (IDE)", null, null);
    public static readonly ExternalEditorOption Cursor = new("cursor", "Cursor", "Cursor", "cursor");
    public static readonly ExternalEditorOption VisualStudioCode = new(
        "vscode",
        "VS Code",
        "Visual Studio Code",
        "code");
    public static readonly ExternalEditorOption Windsurf = new("windsurf", "Windsurf", "Windsurf", "windsurf");
    public static readonly ExternalEditorOption Zed = new("zed", "Zed", "Zed", "zed");
    public static readonly ExternalEditorOption Rider = new("rider", "Rider", "Rider", "rider");
    public static readonly ExternalEditorOption SublimeText = new("sublime", "Sublime Text", "Sublime Text", "subl");
    public static readonly ExternalEditorOption Xcode = new("xcode", "Xcode", "Xcode", null);
    public static readonly ExternalEditorOption SystemDefault = new(SystemDefaultId, "System Default", null, null);

    public static readonly IReadOnlyList<ExternalEditorOption> KnownCodeEditors =
    [
        Cursor,
        VisualStudioCode,
        Windsurf,
        Zed,
        Rider,
        SublimeText,
        Xcode
    ];

    public static readonly IReadOnlyList<ExternalEditorOption> AllOptions =
    [
        Auto,
        Cursor,
        VisualStudioCode,
        Windsurf,
        Zed,
        Rider,
        SublimeText,
        Xcode,
        SystemDefault
    ];

    public static ExternalEditorOption? FindById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        foreach (ExternalEditorOption option in AllOptions)
        {
            if (string.Equals(option.Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return option;
            }
        }

        return null;
    }
}
