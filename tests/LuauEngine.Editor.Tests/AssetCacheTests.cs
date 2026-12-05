using LuauEngine.Assets;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class AssetCacheTests
{
    [Fact]
    public void LoadCachesUntilSourceWriteTimeChanges()
    {
        using TempAssetProject project = new();
        string scriptPath = project.WriteAsset("scripts/player.luau", "print('one')\n");
        AssetDatabase database = new(project.RootPath);
        database.Refresh();
        AssetId id = database.Assets[0].Id;

        ScriptSource first = database.Load<ScriptSource>(id);
        ScriptSource second = database.Load<ScriptSource>(id);
        File.WriteAllText(scriptPath, "print('two')\n");
        File.SetLastWriteTimeUtc(scriptPath, DateTime.UtcNow.AddSeconds(2));
        ScriptSource third = database.Load<ScriptSource>(id);

        Assert.Same(first, second);
        Assert.NotSame(first, third);
        Assert.Contains("two", third.Text);
    }
}
