using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    private void UpdateFilteredAssets()
    {
        FilteredAssets.Clear();
        foreach (var asset in allAssets)
        {
            var matchesName = asset.Name.Contains(AssetFilter, StringComparison.OrdinalIgnoreCase);
            var matchesPath = asset.Path.Contains(AssetFilter, StringComparison.OrdinalIgnoreCase);
            if (matchesName || matchesPath)
            {
                FilteredAssets.Add(asset);
            }
        }
    }

    private static List<AssetItem> CreateStarterAssets()
    {
        return new List<AssetItem>
        {
            new AssetItem("Main Scene", "Scene", "assets/scenes/main.scene"),
            new AssetItem("Player Movement", "Luau Script", "assets/scripts/player_movement.luau"),
            new AssetItem("Camera Follow", "Luau Script", "assets/scripts/camera_follow.luau"),
            new AssetItem("Player", "Prefab", "assets/prefabs/player.prefab"),
            new AssetItem("Ground", "Material", "assets/materials/ground.material"),
            new AssetItem("Prototype Grid", "Texture", "assets/textures/prototype_grid.png")
        };
    }
}
