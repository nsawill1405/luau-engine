using System.ComponentModel;
using LuauEngine.Assets;
using LuauEngine.Mcp.Workspace;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace LuauEngine.Mcp.Tools;

[McpServerToolType]
public static class AssetTools
{
    [McpServerTool(Name = "list_assets")]
    [Description("Refreshes the workspace asset database and returns all imported asset records.")]
    public static IReadOnlyList<AssetRecord> ListAssets(WorkspaceRoot root)
    {
        AssetDatabase database = CreateDatabase(root);
        database.Refresh();
        return database.Assets;
    }

    [McpServerTool(Name = "refresh_assets")]
    [Description(
        "Refreshes the workspace asset database and returns added, removed, moved, " +
        "orphaned, conflicting, and invalid assets.")]
    public static AssetRefreshResult RefreshAssets(WorkspaceRoot root)
    {
        AssetDatabase database = CreateDatabase(root);
        return database.Refresh();
    }

    private static AssetDatabase CreateDatabase(WorkspaceRoot root)
    {
        ArgumentNullException.ThrowIfNull(root);
        string assetsPath = Path.Combine(root.FullPath, "assets");
        if (!Directory.Exists(assetsPath))
        {
            throw new McpException(
                "Workspace root '" + root.FullPath + "' has no assets/ directory.");
        }

        return new AssetDatabase(root.FullPath);
    }
}
