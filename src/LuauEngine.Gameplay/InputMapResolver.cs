using LuauEngine.Assets;
using LuauEngine.Runtime;

namespace LuauEngine.Gameplay;

public static class InputMapResolver
{
    public static InputMap Resolve(AssetDatabase? assets)
    {
        if (assets is null)
        {
            return InputMap.Default;
        }

        AssetRecord[] records = assets.Assets
            .Where(record => record.Type == AssetType.InputMap)
            .OrderBy(record => record.RelativePath, StringComparer.Ordinal)
            .ToArray();
        if (records.Length == 0)
        {
            return InputMap.Default;
        }

        if (records.Length > 1)
        {
            string paths = string.Join(", ", records.Select(record => record.RelativePath));
            throw new InvalidOperationException(
                "Project contains multiple input maps (" + paths + "). Keep exactly one .inputmap asset.");
        }

        return assets.Load<InputMap>(records[0].Id);
    }
}
