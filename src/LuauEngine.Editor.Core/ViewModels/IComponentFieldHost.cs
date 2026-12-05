using LuauEngine.Assets;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Core.ViewModels;

// the field view models hand parsed edits here so history, validation and play-mode checks live in one place
internal interface IComponentFieldHost
{
    IReadOnlyList<AssetItem> AssetsOfType(AssetType assetType);

    void CommitFieldEdit(ComponentFieldViewModel fieldViewModel, object value);

    void RejectFieldEdit(ComponentFieldViewModel fieldViewModel, string reason);
}
