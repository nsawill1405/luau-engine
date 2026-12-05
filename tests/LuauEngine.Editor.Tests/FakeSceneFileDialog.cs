using LuauEngine.Editor.Core.Services;

namespace LuauEngine.Editor.Tests;

internal sealed class FakeSceneFileDialog : ISceneFileDialog
{
    public string? SavePath { get; set; }

    public string? OpenPath { get; set; }

    public int SavePromptCount { get; private set; }

    public int OpenPromptCount { get; private set; }

    public string? LastSuggestedName { get; private set; }

    public Task<string?> PickSavePathAsync(string suggestedName)
    {
        SavePromptCount += 1;
        LastSuggestedName = suggestedName;
        return Task.FromResult(SavePath);
    }

    public Task<string?> PickOpenPathAsync()
    {
        OpenPromptCount += 1;
        return Task.FromResult(OpenPath);
    }
}
