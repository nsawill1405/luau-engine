namespace LuauEngine.Editor.Core.Services;

public interface ISceneFileDialog
{
    Task<string?> PickSavePathAsync(string suggestedName);

    Task<string?> PickOpenPathAsync();
}
