using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Interactivity;
using LuauEngine.Editor.Input;

namespace LuauEngine.Editor.Views;

public partial class EditorMenuBar : UserControl
{
    public EditorMenuBar()
    {
        InitializeComponent();
        ShowShortcutGestures(EditorShortcuts.ForCurrentPlatform());
    }

    private async void ExportMacOsApp_Click(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not LuauEngine.Editor.Core.ViewModels.MainWindowViewModel viewModel)
        {
            return;
        }

        TopLevel? topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
        {
            return;
        }

        var pickerOptions = new FolderPickerOpenOptions
        {
            Title = "Choose export folder",
            AllowMultiple = false
        };
        if (viewModel.AssetProjectRootPath is string projectRoot)
        {
            string suggested = Path.Combine(projectRoot, "exports");
            string startFolder = Directory.Exists(suggested) ? suggested : projectRoot;
            IStorageFolder? startLocation =
                await topLevel.StorageProvider.TryGetFolderFromPathAsync(new System.Uri(startFolder));
            if (startLocation is not null)
            {
                pickerOptions.SuggestedStartLocation = startLocation;
            }
        }

        var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(pickerOptions);
        if (folders.Count == 0 || folders[0].TryGetLocalPath() is not string folderPath)
        {
            return;
        }

        LuauEngine.Editor.Core.Services.MacOsExportResult? result = viewModel.ExportMacOsApp(folderPath);
        if (result is null)
        {
            return;
        }

        if (OperatingSystem.IsMacOS())
        {
            // reveals the finished bundle in Finder
            var reveal = new System.Diagnostics.ProcessStartInfo("open")
            {
                UseShellExecute = false
            };
            reveal.ArgumentList.Add("-R");
            reveal.ArgumentList.Add(result.AppBundlePath);
            System.Diagnostics.Process.Start(reveal);
        }
    }

    private void JoinButton_Click(object? sender, RoutedEventArgs args)
    {
        if (DataContext is LuauEngine.Editor.Core.ViewModels.MainWindowViewModel viewModel)
        {
            viewModel.OpenJoinDialogCommand.Execute(null);
        }
    }

    private void RibbonTab_Click(object? sender, RoutedEventArgs args)
    {
        if (sender is not Button clicked || clicked.Tag is not string tabName)
        {
            return;
        }

        SetActiveTab(HomeTabButton, HomeRibbon, tabName == "Home");
        SetActiveTab(ModelTabButton, ModelRibbon, tabName == "Model");
        SetActiveTab(UiTabButton, UiRibbon, tabName == "UI");
        SetActiveTab(ScriptTabButton, ScriptRibbon, tabName == "Script");
        SetActiveTab(NetworkTabButton, NetworkRibbon, tabName == "Network");
        SetActiveTab(ViewTabButton, ViewRibbon, tabName == "View");
    }

    private static void SetActiveTab(Button tabButton, Control ribbonContent, bool isActive)
    {
        tabButton.Classes.Set("tabActive", isActive);
        ribbonContent.IsVisible = isActive;
    }

    // input gestures on menu items are display only, MainWindow routes the actual keys
    private void ShowShortcutGestures(EditorShortcuts shortcuts)
    {
        NewSceneItem.InputGesture = shortcuts.NewScene;
        OpenSceneItem.InputGesture = shortcuts.OpenScene;
        SaveSceneItem.InputGesture = shortcuts.SaveScene;
        SaveSceneAsItem.InputGesture = shortcuts.SaveSceneAs;
        UndoItem.InputGesture = shortcuts.Undo[0];
        RedoItem.InputGesture = shortcuts.Redo[0];
        DuplicateItem.InputGesture = shortcuts.Duplicate;
        DeleteItem.InputGesture = shortcuts.Delete[0];
        MoveUpItem.InputGesture = shortcuts.MoveUp;
        MoveDownItem.InputGesture = shortcuts.MoveDown;
    }
}
