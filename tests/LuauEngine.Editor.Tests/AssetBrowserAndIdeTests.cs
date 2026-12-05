using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.Services;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Views;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class AssetBrowserAndIdeTests
{
    private const int WindowWidth = 1440;
    private const int WindowHeight = 900;

    [Fact]
    public void FolderTreeNavigationBreadcrumbsAndSearchWorkLikeUnity()
    {
        using TempAssetProject project = new();
        project.WriteAsset("scenes/main.scene", SceneSerializer.Serialize(new SceneDocument()));
        project.WriteAsset("scripts/player.luau", "return {}\n");
        Directory.CreateDirectory(Path.Combine(project.RootPath, "assets", "empty_folder"));

        FakeExternalEditorLauncher launcher = new();
        MainWindowViewModel viewModel = new(new FakeSceneFileDialog(), externalEditorLauncher: launcher);
        viewModel.OpenScenePath(Path.Combine(project.RootPath, "assets", "scenes", "main.scene"));

        Assert.True(viewModel.HasAssetProject);
        AssetFolderNode root = Assert.Single(viewModel.AssetFolders);
        Assert.Equal("Assets", root.Name);
        Assert.Contains(root.Children, child => child.Name == "empty_folder");
        Assert.Contains(root.Children, child => child.Name == "scripts");
        Assert.False(viewModel.CanNavigateUpFolder);

        viewModel.NavigateToFolderCommand.Execute("assets/scripts");
        Assert.True(viewModel.CanNavigateUpFolder);
        Assert.Equal(2, viewModel.AssetBreadcrumbs.Count);
        Assert.Equal("scripts", viewModel.AssetBreadcrumbs[1].Name);
        AssetBrowserEntry scriptEntry = Assert.Single(viewModel.CurrentFolderEntries);
        Assert.Equal("player.luau", scriptEntry.Name);
        Assert.Equal(AssetEntryKind.Script, scriptEntry.Kind);

        viewModel.NavigateUpFolderCommand.Execute(null);
        Assert.False(viewModel.CanNavigateUpFolder);
        Assert.Single(viewModel.AssetBreadcrumbs);

        viewModel.AssetFilter = "player";
        AssetBrowserEntry searchHit = Assert.Single(viewModel.CurrentFolderEntries);
        Assert.Equal("assets/scripts/player.luau", searchHit.RelativePath);
    }

    [Fact]
    public void OpeningScriptsShadersScenesAndFoldersRoutesProperly()
    {
        using TempAssetProject project = new();
        string mainScene = Path.Combine(project.RootPath, "assets", "scenes", "main.scene");
        string secondScene = Path.Combine(project.RootPath, "assets", "scenes", "level2.scene");
        SceneDocument level2 = new();
        level2.CreateObject("LevelTwoRoot").AddComponent(new TransformComponent());
        project.WriteAsset("scenes/main.scene", SceneSerializer.Serialize(new SceneDocument()));
        project.WriteAsset("scenes/level2.scene", SceneSerializer.Serialize(level2));
        project.WriteAsset("scripts/hero.luau", "return {}\n");
        project.WriteAsset("shaders/toon.shader", AssetFileTemplates.DefaultShaderContent);

        FakeExternalEditorLauncher launcher = new();
        MainWindowViewModel viewModel = new(new FakeSceneFileDialog(), externalEditorLauncher: launcher);
        viewModel.OpenScenePath(mainScene);
        viewModel.SelectedExternalEditor = ExternalEditorCatalog.Cursor;
        Assert.Equal("cursor", launcher.SavedEditorId);

        viewModel.NavigateToFolderCommand.Execute("assets/scripts");
        viewModel.OpenAssetEntryCommand.Execute(viewModel.CurrentFolderEntries.Single());
        Assert.Single(launcher.OpenedCodeFiles);
        Assert.EndsWith("hero.luau", launcher.OpenedCodeFiles[0].FullPath);
        Assert.Equal("cursor", launcher.OpenedCodeFiles[0].PreferredEditorId);

        viewModel.NavigateToFolderCommand.Execute("assets/shaders");
        viewModel.OpenAssetEntryCommand.Execute(viewModel.CurrentFolderEntries.Single());
        Assert.Equal(2, launcher.OpenedCodeFiles.Count);
        Assert.EndsWith("toon.shader", launcher.OpenedCodeFiles[1].FullPath);

        viewModel.NavigateToFolderCommand.Execute("assets/scenes");
        AssetBrowserEntry level2Entry = viewModel.CurrentFolderEntries.Single(e => e.Name == "level2.scene");
        viewModel.OpenAssetEntryCommand.Execute(level2Entry);
        Assert.Equal("level2.scene", viewModel.SceneFileName);
        Assert.Contains(viewModel.Document.Objects, obj => obj.Name == "LevelTwoRoot");
    }

    [Fact]
    public void CreateCommandsGenerateValidFilesAndFoldersInCurrentDirectory()
    {
        using TempAssetProject project = new();
        string scenePath = Path.Combine(project.RootPath, "assets", "scenes", "main.scene");
        project.WriteAsset("scenes/main.scene", SceneSerializer.Serialize(new SceneDocument()));

        FakeExternalEditorLauncher launcher = new();
        MainWindowViewModel viewModel = new(new FakeSceneFileDialog(), externalEditorLauncher: launcher);
        viewModel.OpenScenePath(scenePath);

        viewModel.CreateAssetFolderCommand.Execute(null);
        Assert.True(Directory.Exists(Path.Combine(project.RootPath, "assets", "NewFolder")));

        viewModel.NavigateToFolderCommand.Execute("assets/NewFolder");
        viewModel.CreateNewScriptCommand.Execute(null);
        viewModel.CreateNewMaterialCommand.Execute(null);
        viewModel.CreateNewShaderCommand.Execute(null);
        viewModel.CreateNewPostEffectCommand.Execute(null);

        string folder = Path.Combine(project.RootPath, "assets", "NewFolder");
        Assert.True(File.Exists(Path.Combine(folder, "new_script.luau")));
        Assert.True(File.Exists(Path.Combine(folder, "new_material.material")));
        Assert.True(File.Exists(Path.Combine(folder, "new_shader.shader")));
        Assert.True(File.Exists(Path.Combine(folder, "new_post_effect.post")));
        Assert.Equal(3, launcher.OpenedCodeFiles.Count);
    }

    [Fact]
    public void MacOsExternalEditorLauncherPersistsPreferenceAndFailsLoudlyForMissingFile()
    {
        string tempSettings = Path.Combine(Path.GetTempPath(), "luau-engine-ide-test-" + Guid.NewGuid() + ".json");
        try
        {
            MacOsExternalEditorLauncher launcher = new(tempSettings);
            Assert.Equal(ExternalEditorCatalog.AutoId, launcher.LoadSavedEditorId());
            launcher.SaveEditorId(ExternalEditorCatalog.Cursor.Id);
            Assert.Equal(ExternalEditorCatalog.Cursor.Id, launcher.LoadSavedEditorId());

            ExternalEditorLaunchResult failed = launcher.OpenWithSystemDefault(
                Path.Combine(Path.GetTempPath(), "definitely-missing-" + Guid.NewGuid() + ".luau"));
            Assert.False(failed.Succeeded);
            Assert.False(string.IsNullOrWhiteSpace(failed.ErrorMessage));
        }
        finally
        {
            if (File.Exists(tempSettings))
            {
                File.Delete(tempSettings);
            }
        }
    }

    [AvaloniaFact]
    public void DoubleClickingScriptInBottomDockOpensIdeAndCapturesBrowserScreenshots()
    {
        string coinRunScene = Path.Combine(
            FindRepositoryRoot(),
            "samples",
            "coin-run",
            "assets",
            "scenes",
            "main.scene");
        FakeExternalEditorLauncher launcher = new();
        MainWindowViewModel viewModel = new(new FakeSceneFileDialog(), externalEditorLauncher: launcher);
        viewModel.OpenScenePath(coinRunScene);
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);

        TabControl tabs = window.GetVisualDescendants().OfType<TabControl>().Single();
        tabs.SelectedIndex = 1;
        Dispatcher.UIThread.RunJobs();

        string outputDir = Path.Combine(FindRepositoryRoot(), "artifacts", "ui-verify");
        Directory.CreateDirectory(outputDir);
        CaptureWindow(window, Path.Combine(outputDir, "assets-browser.png"));

        viewModel.NavigateToFolderCommand.Execute("assets/scripts");
        Dispatcher.UIThread.RunJobs();
        CaptureWindow(window, Path.Combine(outputDir, "assets-scripts-folder.png"));

        BottomDock bottomDock = window.GetVisualDescendants().OfType<BottomDock>().Single();
        ListBox gridList = bottomDock.FindControl<ListBox>("AssetGridList")!;
        ListBoxItem coinTile = gridList.GetVisualDescendants()
            .OfType<ListBoxItem>()
            .First(item => item.DataContext is AssetBrowserEntry entry && entry.Name == "coin.luau");
        Avalonia.Point? tileCenter = coinTile.TranslatePoint(
            new Avalonia.Point(coinTile.Bounds.Width * 0.5, coinTile.Bounds.Height * 0.5),
            window);
        Assert.NotNull(tileCenter);

        // simulate a real left double-click on the coin.luau tile
        window.MouseDown(tileCenter.Value, MouseButton.Left);
        window.MouseUp(tileCenter.Value, MouseButton.Left);
        window.MouseDown(tileCenter.Value, MouseButton.Left);
        window.MouseUp(tileCenter.Value, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Single(launcher.OpenedCodeFiles);
        Assert.EndsWith("coin.luau", launcher.OpenedCodeFiles[0].FullPath);

        // Enter on the focused tile opens it too
        coinTile.Focus();
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, launcher.OpenedCodeFiles.Count);

        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    private static void CaptureWindow(MainWindow window, string outputPath)
    {
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        frame.Save(outputPath);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "LuauEngine.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find LuauEngine.sln.");
    }
}
