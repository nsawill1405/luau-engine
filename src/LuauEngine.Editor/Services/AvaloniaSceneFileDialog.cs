using Avalonia.Controls;
using Avalonia.Platform.Storage;
using LuauEngine.Editor.Core.Services;

namespace LuauEngine.Editor.Services;

public sealed class AvaloniaSceneFileDialog : ISceneFileDialog
{
    private const string SceneFileExtension = "scene";

    private static readonly FilePickerFileType SceneFileType = new("Luau scene")
    {
        Patterns = new[] { "*.scene" }
    };

    private readonly TopLevel owner;

    public AvaloniaSceneFileDialog(TopLevel owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        this.owner = owner;
    }

    public async Task<string?> PickSavePathAsync(string suggestedName)
    {
        FilePickerSaveOptions options = new()
        {
            Title = "Save Scene",
            SuggestedFileName = suggestedName,
            DefaultExtension = SceneFileExtension,
            ShowOverwritePrompt = true,
            FileTypeChoices = new[] { SceneFileType }
        };

        IStorageFile? file = await owner.StorageProvider.SaveFilePickerAsync(options);
        if (file is null)
        {
            return null;
        }

        return RequireLocalPath(file);
    }

    public async Task<string?> PickOpenPathAsync()
    {
        FilePickerOpenOptions options = new()
        {
            Title = "Open Scene",
            AllowMultiple = false,
            FileTypeFilter = new[] { SceneFileType }
        };

        IReadOnlyList<IStorageFile> files = await owner.StorageProvider.OpenFilePickerAsync(options);
        if (files.Count == 0)
        {
            return null;
        }

        return RequireLocalPath(files[0]);
    }

    private static string RequireLocalPath(IStorageFile file)
    {
        string? localPath = file.TryGetLocalPath();
        if (localPath is null)
        {
            string message = $"The selected scene file '{file.Name}' is not on the local file system.";
            throw new InvalidOperationException(message);
        }

        return localPath;
    }
}
