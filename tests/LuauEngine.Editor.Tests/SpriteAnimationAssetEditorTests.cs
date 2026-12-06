using LuauEngine.Assets;
using LuauEngine.Editor.Core.ViewModels;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SpriteAnimationAssetEditorTests
{
    [Fact]
    public void EditorLoadsAtlasSettingsAndClips()
    {
        using TempDirectory directory = new();
        string path = Path.Combine(directory.Path, "hero.spriteanim");
        File.WriteAllText(path, ValidJson(Guid.NewGuid()));

        SpriteAnimationAssetEditorViewModel editor = SpriteAnimationAssetEditorViewModel.Load(
            path,
            "assets/hero.spriteanim",
            () => { });

        Assert.Equal("16", editor.FrameWidthText);
        Assert.Equal(2, editor.Clips.Count);
        Assert.Equal("run", editor.Clips[1].Name);
        Assert.Equal("0, 1", editor.Clips[1].FramesText);
        Assert.True(editor.Clips[1].Loop);
        Assert.False(editor.HasValidationError);
    }

    [Fact]
    public void EditorSavesCanonicalJsonAndRejectsBadClips()
    {
        using TempDirectory directory = new();
        string path = Path.Combine(directory.Path, "hero.spriteanim");
        File.WriteAllText(path, ValidJson(Guid.NewGuid()));
        int saves = 0;
        SpriteAnimationAssetEditorViewModel editor = SpriteAnimationAssetEditorViewModel.Load(
            path,
            "assets/hero.spriteanim",
            () => saves++);
        editor.FrameWidthText = "32";
        editor.Clips[0].FramesText = "1, 0";
        editor.Clips[0].FramesPerSecondText = "8";
        editor.StatesText = "idle | idle | 1\nrun | run | 1.5";
        editor.TransitionsText = "idle | run | speed | greater | 0.5";

        editor.SaveCommand.Execute(null);
        SpriteAnimationData saved = SpriteAnimationSerializer.Deserialize(File.ReadAllText(path));

        Assert.Equal(1, saves);
        Assert.Equal(32, saved.FrameWidth);
        Assert.Equal(new[] { 1, 0 }, saved.Clips[0].Frames);
        Assert.Equal(8.0, saved.Clips[0].FramesPerSecond);
        Assert.Equal(2, saved.States.Count);
        Assert.Equal("run", saved.States[1].Name);
        Assert.Equal(1.5, saved.States[1].Speed);
        SpriteAnimationTransitionData transition = Assert.Single(saved.Transitions);
        Assert.Equal("idle", transition.From);
        Assert.Equal(SpriteAnimationTransitionCondition.Greater, transition.Condition);

        editor.Clips[0].FramesText = "not-a-frame";
        editor.SaveCommand.Execute(null);
        Assert.True(editor.HasValidationError);
        Assert.Contains("comma-separated", editor.ValidationError);
    }

    [Fact]
    public void SerializerRoundTripsAnimationData()
    {
        AssetId texture = new(Guid.NewGuid());
        SpriteAnimationData data = new(
            texture,
            24,
            32,
            1,
            2,
            new[]
            {
                new SpriteAnimationClipData("idle", new[] { 0 }, 2.0, true),
                new SpriteAnimationClipData("dash", new[] { 3, 4, 5 }, 12.0, false)
            });

        SpriteAnimationData loaded = SpriteAnimationSerializer.Deserialize(SpriteAnimationSerializer.Serialize(data));

        Assert.Equal(data.Texture, loaded.Texture);
        Assert.Equal(data.FrameWidth, loaded.FrameWidth);
        Assert.Equal(data.FrameHeight, loaded.FrameHeight);
        Assert.Equal(data.Spacing, loaded.Spacing);
        Assert.Equal(data.Margin, loaded.Margin);
        Assert.Equal(data.Clips.Count, loaded.Clips.Count);
        for (int index = 0; index < data.Clips.Count; index++)
        {
            Assert.Equal(data.Clips[index].Name, loaded.Clips[index].Name);
            Assert.Equal(data.Clips[index].Frames, loaded.Clips[index].Frames);
            Assert.Equal(data.Clips[index].FramesPerSecond, loaded.Clips[index].FramesPerSecond);
            Assert.Equal(data.Clips[index].Loop, loaded.Clips[index].Loop);
        }
    }

    private static string ValidJson(Guid texture)
    {
        return "{\"formatVersion\":1,\"texture\":\"" + texture + "\",\"frameWidth\":16,\"frameHeight\":16," +
            "\"spacing\":0,\"margin\":0,\"clips\":[" +
            "{\"name\":\"idle\",\"frames\":[0],\"framesPerSecond\":4,\"loop\":true}," +
            "{\"name\":\"run\",\"frames\":[0,1],\"framesPerSecond\":6,\"loop\":true}" +
            "]}";
    }

    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            string id = Guid.NewGuid().ToString("N");
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "spriteanim-editor-" + id);
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
