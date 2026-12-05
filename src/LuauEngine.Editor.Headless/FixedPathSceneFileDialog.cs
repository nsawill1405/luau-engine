using LuauEngine.Editor.Core.Services;

namespace LuauEngine.Editor.Headless;

public sealed class FixedPathSceneFileDialog : ISceneFileDialog
{
    private readonly string? openPath;

    public FixedPathSceneFileDialog(string? openPath)
    {
        this.openPath = openPath;
    }

    public Task<string?> PickSavePathAsync(string suggestedName)
    {
        return Task.FromResult<string?>(null);
    }

    public Task<string?> PickOpenPathAsync()
    {
        return Task.FromResult(openPath);
    }
}
