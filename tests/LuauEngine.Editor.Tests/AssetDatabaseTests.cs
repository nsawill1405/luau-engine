using LuauEngine.Assets;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class AssetDatabaseTests
{
    [Fact]
    public void AssetIdUsesDFormatAndRejectsInvalidValues()
    {
        Guid guid = Guid.NewGuid();
        AssetId id = new(guid);

        Assert.Equal(guid.ToString("D"), id.ToString());
        Assert.Equal(id, AssetId.Parse(id.ToString()));
        Assert.Throws<FormatException>(() => AssetId.Parse(guid.ToString("N")));
        Assert.Throws<FormatException>(() => AssetId.Parse(Guid.Empty.ToString("D")));
    }

    [Fact]
    public void RefreshCreatesMetaAndKeepsIdStable()
    {
        using TempAssetProject project = new();
        project.WriteAsset("scripts/player.luau", "print('hi')\n");
        AssetDatabase database = new(project.RootPath);

        AssetRefreshResult first = database.Refresh();
        string metaPath = Path.Combine(project.AssetsPath, "scripts", "player.luau.meta");
        AssetId firstId = database.Assets[0].Id;
        AssetRefreshResult second = database.Refresh();

        Assert.Single(first.Added);
        Assert.True(File.Exists(metaPath));
        Assert.Equal(firstId, database.Assets[0].Id);
        Assert.Empty(second.Added);
        Assert.Empty(second.Errors);
        Assert.True(database.TryGetId("assets/scripts/player.luau", out AssetId byPath));
        Assert.Equal(firstId, byPath);
        Assert.True(database.TryGetRecord(firstId, out AssetRecord record));
        Assert.Equal(AssetType.Script, record.Type);
    }

    [Fact]
    public void RefreshDetectsMoveWhenSourceAndMetaMoveTogether()
    {
        using TempAssetProject project = new();
        string sourcePath = project.WriteAsset("scripts/player.luau", "print('hi')\n");
        AssetDatabase database = new(project.RootPath);
        database.Refresh();
        AssetId id = database.Assets[0].Id;
        string movedDirectory = Path.Combine(project.AssetsPath, "gameplay");
        Directory.CreateDirectory(movedDirectory);
        File.Move(sourcePath, Path.Combine(movedDirectory, "player.luau"));
        File.Move(sourcePath + ".meta", Path.Combine(movedDirectory, "player.luau.meta"));

        AssetRefreshResult result = database.Refresh();

        AssetMove move = Assert.Single(result.Moved);
        Assert.Equal(id, move.Id);
        Assert.Equal("assets/scripts/player.luau", move.PreviousRelativePath);
        Assert.Equal("assets/gameplay/player.luau", move.RelativePath);
        Assert.Empty(result.Added);
        Assert.Empty(result.Removed);
    }

    [Fact]
    public void RefreshReportsOrphanedMetaWithoutDeletingIt()
    {
        using TempAssetProject project = new();
        string sourcePath = project.WriteAsset("scripts/player.luau", "print('hi')\n");
        AssetDatabase database = new(project.RootPath);
        database.Refresh();
        File.Delete(sourcePath);

        AssetRefreshResult result = database.Refresh();

        OrphanedAssetMeta orphan = Assert.Single(result.Orphaned);
        Assert.Equal("assets/scripts/player.luau.meta", orphan.MetaPath);
        Assert.Empty(database.Assets);
        Assert.Single(result.Removed);
        Assert.True(File.Exists(sourcePath + ".meta"));
    }

    [Fact]
    public void RefreshReportsDuplicateIdsAndExcludesBothAssets()
    {
        using TempAssetProject project = new();
        project.WriteAsset("scripts/one.luau", "print(1)\n");
        project.WriteAsset("scripts/two.luau", "print(2)\n");
        AssetDatabase database = new(project.RootPath);
        database.Refresh();
        string firstMeta = Path.Combine(project.AssetsPath, "scripts", "one.luau.meta");
        string secondMeta = Path.Combine(project.AssetsPath, "scripts", "two.luau.meta");
        File.WriteAllText(secondMeta, File.ReadAllText(firstMeta));

        AssetRefreshResult result = database.Refresh();

        AssetIdConflict conflict = Assert.Single(result.Conflicts);
        Assert.Equal(2, conflict.RelativePaths.Count);
        Assert.Empty(database.Assets);
    }

    [Fact]
    public void RefreshReportsBadMetaAndIgnoresUnsupportedFiles()
    {
        using TempAssetProject project = new();
        project.WriteAsset("scripts/player.luau", "print('hi')\n");
        project.WriteAsset("notes/readme.txt", "not an asset\n");
        AssetDatabase database = new(project.RootPath);
        database.Refresh();
        File.WriteAllText(
            Path.Combine(project.AssetsPath, "scripts", "player.luau.meta"),
            "{ \"formatVersion\": 1, \"id\": \"not-a-guid\", \"importer\": \"script\" }");

        AssetRefreshResult result = database.Refresh();

        AssetRefreshError error = Assert.Single(result.Errors);
        Assert.Contains("invalid id", error.Message);
        Assert.Empty(database.Assets);
    }

    [Fact]
    public void MetaRejectsUnknownFieldsWrongVersionEmptyGuidAndUnknownImporter()
    {
        AssertMetaFailure(
            "{ \"formatVersion\": 1, \"id\": \"" + Guid.NewGuid() + "\", \"importer\": \"script\", \"extra\": 1 }",
            "unknown field");
        AssertMetaFailure(
            "{ \"formatVersion\": 2, \"id\": \"" + Guid.NewGuid() + "\", \"importer\": \"script\" }",
            "format version");
        AssertMetaFailure(
            "{ \"formatVersion\": 1, \"id\": \"" + Guid.Empty + "\", \"importer\": \"script\" }",
            "invalid id");
        AssertMetaFailure(
            "{ \"formatVersion\": 1, \"id\": \"" + Guid.NewGuid() + "\", \"importer\": \"hologram\" }",
            "unknown importer");
        AssertMetaFailure("{ \"formatVersion\": 1, \"importer\": \"script\" }", "missing 'id'");
    }

    [Fact]
    public void FindProjectRootWalksUpAndReturnsNullOutsideProjects()
    {
        using TempAssetProject project = new();
        string nestedDirectory = Path.Combine(project.AssetsPath, "scenes", "nested");
        Directory.CreateDirectory(nestedDirectory);
        string scenePath = Path.Combine(nestedDirectory, "main.scene");
        File.WriteAllText(scenePath, "{}");

        Assert.Equal(project.RootPath, AssetDatabase.FindProjectRoot(scenePath));
        Assert.Equal(project.RootPath, AssetDatabase.FindProjectRoot(nestedDirectory));

        string outsidePath = Path.Combine(Path.GetTempPath(), "luau-engine-outside-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outsidePath);
        try
        {
            Assert.Null(AssetDatabase.FindProjectRoot(outsidePath));
        }
        finally
        {
            Directory.Delete(outsidePath);
        }
    }

    private static void AssertMetaFailure(string metaJson, string expectedMessage)
    {
        using TempAssetProject project = new();
        project.WriteAsset("scripts/player.luau", "print('hi')\n");
        File.WriteAllText(
            Path.Combine(project.AssetsPath, "scripts", "player.luau.meta"),
            metaJson);
        AssetDatabase database = new(project.RootPath);

        AssetRefreshResult result = database.Refresh();

        AssetRefreshError error = Assert.Single(result.Errors);
        Assert.Contains(expectedMessage, error.Message);
    }

    [Fact]
    public void InputMapAssetsImportAsRuntimeInputMaps()
    {
        using TempAssetProject project = new();
        project.WriteAsset("input.inputmap", LuauEngine.Runtime.InputMapSerializer.DefaultJson());
        AssetDatabase database = new(project.RootPath);
        database.Refresh();

        AssetRecord record = Assert.Single(database.Assets);
        LuauEngine.Runtime.InputMap map = database.Load<LuauEngine.Runtime.InputMap>(record.Id);

        Assert.Equal(AssetType.InputMap, record.Type);
        Assert.Contains("jump", map.ActionNames);
        Assert.Contains("move", map.AxisNames);
    }

}
