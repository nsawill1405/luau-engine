using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class AudioComponentSerializationTests
{
    [Fact]
    public void AudioSourceRoundTripsEveryField()
    {
        AudioSourceComponent original = new()
        {
            ClipAssetId = "6f6b6f58-28f4-48cf-b56b-f06db20dd68e",
            Volume = 0.75,
            Pitch = 1.25,
            Loop = true,
            PlayOnStart = true,
            Spatial = false,
            MinDistance = 2.5,
            MaxDistance = 30.0,
            Priority = 201
        };

        AudioSourceComponent loaded = RoundTrip(original);

        Assert.Equal(original.ClipAssetId, loaded.ClipAssetId);
        Assert.Equal(0.75, loaded.Volume);
        Assert.Equal(1.25, loaded.Pitch);
        Assert.True(loaded.Loop);
        Assert.True(loaded.PlayOnStart);
        Assert.False(loaded.Spatial);
        Assert.Equal(2.5, loaded.MinDistance);
        Assert.Equal(30.0, loaded.MaxDistance);
        Assert.Equal(201, loaded.Priority);
    }

    [Fact]
    public void AudioComponentsUseTheirSceneTypeNames()
    {
        SceneDocument scene = new();
        SceneObject sceneObject = scene.CreateObject("Sound");
        sceneObject.AddComponent(new AudioSourceComponent());
        SceneObject listener = scene.CreateObject("Listener");
        listener.AddComponent(new AudioListenerComponent());

        string json = SceneSerializer.Serialize(scene);

        Assert.Contains("\"type\": \"audioSource\"", json);
        Assert.Contains("\"type\": \"audioListener\"", json);
    }

    [Fact]
    public void AudioSourceCloneCopiesEveryField()
    {
        AudioSourceComponent source = new()
        {
            ClipAssetId = "clip",
            Volume = 2.0,
            Pitch = 0.5,
            Loop = true,
            PlayOnStart = true,
            Spatial = false,
            MinDistance = 4.0,
            MaxDistance = 9.0,
            Priority = 33
        };

        AudioSourceComponent clone = Assert.IsType<AudioSourceComponent>(source.Clone());

        Assert.NotSame(source, clone);
        Assert.Equal("clip", clone.ClipAssetId);
        Assert.Equal(2.0, clone.Volume);
        Assert.Equal(0.5, clone.Pitch);
        Assert.True(clone.Loop);
        Assert.True(clone.PlayOnStart);
        Assert.False(clone.Spatial);
        Assert.Equal(4.0, clone.MinDistance);
        Assert.Equal(9.0, clone.MaxDistance);
        Assert.Equal(33, clone.Priority);
    }

    [Fact]
    public void DeserializerRejectsUnknownAudioSourceField()
    {
        SceneDocument scene = new();
        scene.CreateObject("Sound").AddComponent(new AudioSourceComponent());
        string valid = SceneSerializer.Serialize(scene);
        string json = valid.Replace("\"clipAssetId\"", "\"clipAsset\"", StringComparison.Ordinal);

        Assert.Throws<SceneSerializationException>(() => SceneSerializer.Deserialize(json));
    }

    private static T RoundTrip<T>(T component) where T : EngineComponent
    {
        SceneDocument scene = new();
        scene.CreateObject("Audio Object").AddComponent(component);
        string json = SceneSerializer.Serialize(scene);
        SceneDocument loaded = SceneSerializer.Deserialize(json);
        return loaded.Objects[0].GetComponent<T>()!;
    }
}
