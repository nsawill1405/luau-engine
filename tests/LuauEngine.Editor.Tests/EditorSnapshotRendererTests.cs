using LuauEngine.Editor.Headless;
using Xunit;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class EditorSnapshotRendererTests
{
    private const int StarterEntityCount = 5;

    [Fact]
    public async Task InvalidSceneKeepsStarterSceneAndLogsError()
    {
        using TempSceneFile sceneFile = new();
        File.WriteAllText(sceneFile.Path, "{ not json");
        string outputName = "luau-engine-snapshot-" + Guid.NewGuid().ToString("N") + ".png";
        string outputPath = Path.Combine(Path.GetTempPath(), outputName);

        try
        {
            using EditorSnapshotRenderer renderer = new();
            EditorSnapshot snapshot = await renderer.RenderAsync(sceneFile.Path, 1280, 800, outputPath);

            Assert.True(File.Exists(outputPath));
            Assert.Equal(StarterEntityCount, snapshot.EntityCount);
            Assert.Equal(1280, snapshot.Width);
            Assert.Contains(
                snapshot.RecentConsoleMessages,
                message => message.StartsWith("Error: Could not open scene", StringComparison.Ordinal));
        }
        finally
        {
            File.Delete(outputPath);
        }
    }

    [Fact]
    public void SecondActiveRendererIsRejected()
    {
        using EditorSnapshotRenderer renderer = new();

        Assert.Throws<InvalidOperationException>(() => new EditorSnapshotRenderer());
    }
}
