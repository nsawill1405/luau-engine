using LuauEngine.Assets;
using LuauEngine.Mcp.Tools;
using ModelContextProtocol;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class McpAssetToolTests
{
    [Fact]
    public void RefreshAndListAssetsReturnWorkspaceRecords()
    {
        using TempWorkspace workspace = new();
        workspace.WriteFile("assets/scripts/player.luau", "print('hi')\n");

        AssetRefreshResult refresh = AssetTools.RefreshAssets(workspace.Root);
        IReadOnlyList<AssetRecord> assets = AssetTools.ListAssets(workspace.Root);

        Assert.Single(refresh.Added);
        AssetRecord asset = Assert.Single(assets);
        Assert.Equal("assets/scripts/player.luau", asset.RelativePath);
        Assert.Equal(AssetType.Script, asset.Type);
        Assert.True(File.Exists(Path.Combine(workspace.DirectoryPath, "assets/scripts/player.luau.meta")));
    }

    [Fact]
    public void AssetToolsReturnClearErrorWhenAssetsDirectoryIsMissing()
    {
        using TempWorkspace workspace = new();

        McpException listException = Assert.Throws<McpException>(() => AssetTools.ListAssets(workspace.Root));
        McpException refreshException = Assert.Throws<McpException>(() => AssetTools.RefreshAssets(workspace.Root));

        Assert.Contains("has no assets/ directory", listException.Message);
        Assert.Contains("has no assets/ directory", refreshException.Message);
    }
}
