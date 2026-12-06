using System.Xml.Linq;
using LuauEngine.Editor.Core.Services;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class MacOsExportTests : IDisposable
{
    private readonly string outputRoot = Path.Combine(
        Path.GetTempPath(), "luau-engine-export-test-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void ExportCreatesValidAppBundle()
    {
        using TempAssetProject project = new();
        SceneDocument scene = new();
        scene.CreateObject("Root", null).AddComponent(new TransformComponent());
        string scenePath = project.WriteAsset("scenes/main.scene", SceneSerializer.Serialize(scene));
        project.WriteAsset("textures/note.txt", "asset payload");
        string runtimeDirectory = CreateFakeRuntime();

        MacOsExportOptions options = new(
            project.RootPath,
            "assets/scenes/main.scene",
            outputRoot,
            "Test Game!",
            RuntimeBinaryDirectory: runtimeDirectory);
        MacOsExportResult result = Export(options);

        Assert.EndsWith("Test Game_.app", result.AppBundlePath);
        Assert.True(Directory.Exists(result.AppBundlePath));

        string plistPath = Path.Combine(result.AppBundlePath, "Contents", "Info.plist");
        XDocument plist = XDocument.Load(plistPath);
        string plistText = File.ReadAllText(plistPath);
        Assert.Contains("<string>com.luauengine.game</string>", plistText);
        Assert.Contains("<string>APPL</string>", plistText);
        Assert.Contains("<string>Test Game!</string>", plistText);
        Assert.Contains("<string>Test Game_</string>", plistText);
        Assert.Contains("NSHighResolutionCapable", plistText);
        Assert.NotNull(plist.Root);

        string launcherPath = Path.Combine(result.AppBundlePath, "Contents", "MacOS", "Test Game_");
        Assert.True(File.Exists(launcherPath));
        string launcher = File.ReadAllText(launcherPath);
        Assert.StartsWith("#!/bin/sh", launcher);
        Assert.Contains("--standalone", launcher);
        Assert.Contains("Resources/game/assets/scenes/main.scene", launcher);
        Assert.Contains("LuauEngine.Editor.dll", launcher);
        if (!OperatingSystem.IsWindows())
        {
            UnixFileMode mode = File.GetUnixFileMode(launcherPath);
            Assert.True(mode.HasFlag(UnixFileMode.UserExecute), "launcher is executable");
            Assert.True(mode.HasFlag(UnixFileMode.GroupExecute), "launcher is group executable");
        }

        string gameAsset = Path.Combine(
            result.AppBundlePath, "Contents", "Resources", "game", "assets", "textures", "note.txt");
        Assert.True(File.Exists(gameAsset));
        Assert.Equal("asset payload", File.ReadAllText(gameAsset));
        string copiedScene = Path.Combine(
            result.AppBundlePath, "Contents", "Resources", "game", "assets", "scenes", "main.scene");
        Assert.True(File.Exists(copiedScene));

        string runtimeTarget = Path.Combine(result.AppBundlePath, "Contents", "Resources", "runtime");
        Assert.True(File.Exists(Path.Combine(runtimeTarget, "LuauEngine.Editor.dll")));
        Assert.False(File.Exists(Path.Combine(runtimeTarget, "LuauEngine.Editor.pdb")));
        Assert.True(result.CopiedAssetFiles >= 2);
        Assert.True(result.CopiedRuntimeFiles >= 1);
    }

    [Fact]
    public void ExportXmlEscapesAppNamesInThePlist()
    {
        using TempAssetProject project = new();
        project.WriteAsset("scenes/main.scene", SceneSerializer.Serialize(new SceneDocument()));
        string runtimeDirectory = CreateFakeRuntime();

        MacOsExportResult result = Export(new MacOsExportOptions(
            project.RootPath,
            "assets/scenes/main.scene",
            outputRoot,
            "A&B <Game>",
            RuntimeBinaryDirectory: runtimeDirectory));

        string plistText = File.ReadAllText(Path.Combine(result.AppBundlePath, "Contents", "Info.plist"));
        Assert.Contains("A&amp;B &lt;Game&gt;", plistText);
        XDocument.Parse(plistText);
    }

    [Fact]
    public void ExportRejectsProjectWithoutAssets()
    {
        string bareProject = Path.Combine(outputRoot, "bare");
        Directory.CreateDirectory(bareProject);

        Assert.Throws<InvalidOperationException>(() => Export(new MacOsExportOptions(
            bareProject,
            "assets/scenes/main.scene",
            outputRoot,
            "Game")));
    }

    [Fact]
    public void ExportRejectsMissingEntryScene()
    {
        using TempAssetProject project = new();

        Assert.Throws<InvalidOperationException>(() => Export(new MacOsExportOptions(
            project.RootPath,
            "assets/scenes/nope.scene",
            outputRoot,
            "Game")));
    }

    [Fact]
    public async Task ViewModelExportsTheOpenProject()
    {
        using TempAssetProject project = new();
        SceneDocument scene = new();
        scene.CreateObject("Root", null).AddComponent(new TransformComponent());
        string scenePath = project.WriteAsset("scenes/main.scene", SceneSerializer.Serialize(scene));
        FakeSceneFileDialog dialog = new() { OpenPath = scenePath };
        MainWindowViewModel viewModel = new(dialog);
        await viewModel.OpenSceneCommand.ExecuteAsync(null);

        MacOsExportResult? result = viewModel.ExportMacOsApp(outputRoot);

        Assert.NotNull(result);
        Assert.True(Directory.Exists(result!.AppBundlePath));
        string copiedScene = Path.Combine(
            result.AppBundlePath, "Contents", "Resources", "game", "assets", "scenes", "main.scene");
        Assert.True(File.Exists(copiedScene));
        Assert.True(File.Exists(Path.Combine(result.AppBundlePath, "Contents", "Info.plist")));
    }

    [Fact]
    public async Task ViewModelExportLogsFailureWhenNothingIsOpen()
    {
        FakeSceneFileDialog dialog = new();
        MainWindowViewModel viewModel = new(dialog);
        await Task.Yield();

        MacOsExportResult? result = viewModel.ExportMacOsApp(outputRoot);

        Assert.Null(result);
    }

    private static MacOsExportResult Export(MacOsExportOptions options)
    {
        return MacOsAppExporter.Export(options);
    }

    private string CreateFakeRuntime()
    {
        string runtimeDirectory = Path.Combine(outputRoot, "fake-runtime-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(runtimeDirectory);
        File.WriteAllText(Path.Combine(runtimeDirectory, "LuauEngine.Editor.dll"), "dll");
        File.WriteAllText(Path.Combine(runtimeDirectory, "LuauEngine.Editor.pdb"), "pdb");
        File.WriteAllText(Path.Combine(runtimeDirectory, "LuauEngine.Editor"), "host");
        return runtimeDirectory;
    }

    public void Dispose()
    {
        if (Directory.Exists(outputRoot))
        {
            Directory.Delete(outputRoot, recursive: true);
        }
    }
}
