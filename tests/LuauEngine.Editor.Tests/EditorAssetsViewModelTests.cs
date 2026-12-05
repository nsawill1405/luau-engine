using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class EditorAssetsViewModelTests
{
    [Fact]
    public async Task OpeningSceneInsideStarterProjectListsAssets()
    {
        using TempAssetProject project = new();
        CopyStarterAssets(project.RootPath);
        string scenePath = Path.Combine(project.RootPath, "assets", "scenes", "main.scene");
        FakeSceneFileDialog dialog = new() { OpenPath = scenePath };
        MainWindowViewModel viewModel = new(dialog);

        await viewModel.OpenSceneCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsAssetEmptyStateVisible);
        Assert.Equal(4, viewModel.FilteredAssets.Count);
        Assert.Contains(viewModel.FilteredAssets, asset => asset.Name == "main" && asset.AssetType == "Scene");
        Assert.Contains(
            viewModel.FilteredAssets,
            asset => asset.Name == "player_movement" && asset.AssetType == "Luau Script");
        Assert.Contains(viewModel.FilteredAssets, asset => asset.Name == "crate" && asset.AssetType == "Mesh");
        Assert.Contains(viewModel.FilteredAssets, asset => asset.Name == "crate" && asset.AssetType == "Material");
        Assert.All(viewModel.FilteredAssets, asset => Assert.NotEqual(Guid.Empty, asset.Id.Value));
    }

    [Fact]
    public async Task OpeningSceneOutsideProjectShowsEmptyState()
    {
        using TempSceneFile file = new();
        SceneDocument document = new();
        document.CreateObject("Outside").AddComponent(new TransformComponent());
        File.WriteAllText(file.Path, SceneSerializer.Serialize(document));
        FakeSceneFileDialog dialog = new() { OpenPath = file.Path };
        MainWindowViewModel viewModel = new(dialog);

        await viewModel.OpenSceneCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsAssetEmptyStateVisible);
        Assert.Empty(viewModel.FilteredAssets);
    }

    [Fact]
    public async Task RefreshAssetsPicksUpNewFileAndLogsSummary()
    {
        using TempAssetProject project = new();
        CopyStarterAssets(project.RootPath);
        string scenePath = Path.Combine(project.RootPath, "assets", "scenes", "main.scene");
        FakeSceneFileDialog dialog = new() { OpenPath = scenePath };
        MainWindowViewModel viewModel = new(dialog);
        await viewModel.OpenSceneCommand.ExecuteAsync(null);
        project.WriteAsset("scripts/camera_follow.luau", "return {}\n");

        viewModel.RefreshAssetsCommand.Execute(null);

        Assert.Contains(viewModel.FilteredAssets, asset => asset.Name == "camera_follow");
        Assert.Contains(
            viewModel.ConsoleEntries,
            entry => entry.Message.Contains("Refreshed assets: 1 added"));
    }

    [Fact]
    public async Task AssetFilterMatchesNamesAndPathsInProject()
    {
        using TempAssetProject project = new();
        CopyStarterAssets(project.RootPath);
        string scenePath = Path.Combine(project.RootPath, "assets", "scenes", "main.scene");
        FakeSceneFileDialog dialog = new() { OpenPath = scenePath };
        MainWindowViewModel viewModel = new(dialog);
        await viewModel.OpenSceneCommand.ExecuteAsync(null);

        viewModel.AssetFilter = "movement";

        Assert.Single(viewModel.FilteredAssets);
        Assert.Equal("player_movement", viewModel.FilteredAssets[0].Name);
    }

    private static void CopyStarterAssets(string destinationRoot)
    {
        string sourceAssets = Path.Combine(FindRepositoryRoot(), "samples", "starter", "assets");
        CopyDirectory(sourceAssets, Path.Combine(destinationRoot, "assets"));
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "samples", "starter", "assets")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find samples/starter/assets.");
    }

    private static void CopyDirectory(string sourceDirectory, string destinationDirectory)
    {
        Directory.CreateDirectory(destinationDirectory);
        foreach (string filePath in Directory.EnumerateFiles(sourceDirectory))
        {
            File.Copy(filePath, Path.Combine(destinationDirectory, Path.GetFileName(filePath)), overwrite: true);
        }

        foreach (string childDirectory in Directory.EnumerateDirectories(sourceDirectory))
        {
            CopyDirectory(
                childDirectory,
                Path.Combine(destinationDirectory, Path.GetFileName(childDirectory)));
        }
    }
}
