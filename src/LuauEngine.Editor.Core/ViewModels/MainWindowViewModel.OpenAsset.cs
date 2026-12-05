using System.Diagnostics;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Core.ViewModels;

// double-clicking a script asset opens it in visual studio code, falling back to the
// system default editor when code is not installed
public partial class MainWindowViewModel
{
    [RelayCommand]
    private void OpenAssetInEditor(AssetItem? asset)
    {
        if (asset is null || asset.Kind != LuauEngine.Assets.AssetType.Script)
        {
            return;
        }

        if (assetProjectRoot is null)
        {
            LogWarning("Could not open " + asset.Name + ": there is no project open.");
            return;
        }

        string fullPath = Path.GetFullPath(Path.Combine(assetProjectRoot, asset.Path));
        if (!File.Exists(fullPath))
        {
            LogWarning("Could not open " + asset.Name + ": the file no longer exists.");
            return;
        }

        if (!TryOpenInVisualStudioCode(fullPath))
        {
            OpenWithSystemDefault(fullPath);
        }
    }

    private bool TryOpenInVisualStudioCode(string fullPath)
    {
        try
        {
            Process.Start("open", "-a \"Visual Studio Code\" \"" + fullPath + "\"")?.Dispose();
            LogInfo("Opened " + Path.GetFileName(fullPath) + " in Visual Studio Code.");
            return true;
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private void OpenWithSystemDefault(string fullPath)
    {
        try
        {
            Process.Start("open", "\"" + fullPath + "\"")?.Dispose();
            LogInfo("Opened " + Path.GetFileName(fullPath) + " with the default editor.");
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            LogWarning("Could not open " + Path.GetFileName(fullPath) + ": " + exception.Message);
        }
    }
}
