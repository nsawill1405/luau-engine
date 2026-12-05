using LuauEngine.Assets;
using LuauEngine.Audio;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class AudioSystemTests
{
    [Fact]
    public void PlayOneShotConvertsSamplesAndStartsAVoice()
    {
        FakeAudioDevice device = new();
        using AudioSystem audio = CreateSystem(device);
        AudioClipData clip = new(1, 44100, new[] { 0.0f, 0.5f, -0.5f, 1.0f });

        SoundHandle handle = audio.PlayOneShot(clip, volume: 0.5, pitch: 1.5);

        Assert.False(handle.IsNone);
        Assert.True(audio.IsPlaying(handle));
        FakeAudioDevice.FakeBuffer buffer = device.Buffers.Values.Single();
        Assert.Equal(new short[] { 0, 16384, -16384, 32767 }, buffer.Samples);
        Assert.Equal(1, buffer.Channels);
        Assert.Equal(44100, buffer.SampleRate);
        FakeAudioDevice.FakeVoice voice = device.Voices[handle.Id];
        Assert.Equal(0.5, voice.Gain);
        Assert.Equal(1.5, voice.Pitch);
        Assert.False(voice.Looping);
    }

    [Fact]
    public void SpatialStereoPlaybackDownmixesToMono()
    {
        FakeAudioDevice device = new();
        using AudioSystem audio = CreateSystem(device);
        AudioClipData clip = new(2, 22050, new[] { 1.0f, -1.0f, 0.5f, 0.5f });

        SoundHandle handle = audio.PlayOneShot(clip, new Vector3(1.0, 2.0, 3.0));

        FakeAudioDevice.FakeBuffer buffer = device.Buffers.Values.Single();
        FakeAudioDevice.FakeVoice voice = device.Voices[handle.Id];
        Assert.Equal(1, buffer.Channels);
        Assert.Equal(new short[] { 0, 16384 }, buffer.Samples);
        Assert.True(voice.Spatial);
        Assert.Equal(new Vector3(1.0, 2.0, 3.0), voice.Position);
    }

    [Fact]
    public void NonSpatialStereoPlaybackKeepsStereoAndIsRelative()
    {
        FakeAudioDevice device = new();
        using AudioSystem audio = CreateSystem(device);
        AudioClipData clip = new(2, 22050, new[] { 0.25f, -0.25f });

        SoundHandle handle = audio.PlayOneShot(clip);

        FakeAudioDevice.FakeBuffer buffer = device.Buffers.Values.Single();
        FakeAudioDevice.FakeVoice voice = device.Voices[handle.Id];
        Assert.Equal(2, buffer.Channels);
        Assert.False(voice.Spatial);
        Assert.Equal(Vector3.Zero, voice.Position);
    }

    [Fact]
    public void VoiceStealingPicksLowestPriorityThenOldest()
    {
        FakeAudioDevice device = new();
        using AudioSystem audio = CreateSystem(device, maxVoices: 2);
        AudioClipData clip = MonoClip();

        SoundHandle first = audio.PlayOneShot(clip, priority: 100);
        SoundHandle second = audio.PlayOneShot(clip, priority: 200);
        SoundHandle third = audio.PlayOneShot(clip, priority: 150);

        Assert.False(third.IsNone);
        Assert.Equal(first.Id, third.Id);
        Assert.False(audio.IsPlaying(first));
        Assert.True(audio.IsPlaying(second));
        Assert.True(audio.IsPlaying(third));
    }

    [Fact]
    public void EqualPriorityStealingPicksTheOldestVoice()
    {
        FakeAudioDevice device = new();
        using AudioSystem audio = CreateSystem(device, maxVoices: 2);
        AudioClipData clip = MonoClip();

        SoundHandle first = audio.PlayOneShot(clip, priority: 100);
        audio.PlayOneShot(clip, priority: 100);
        SoundHandle third = audio.PlayOneShot(clip, priority: 100);

        Assert.Equal(first.Id, third.Id);
    }

    [Fact]
    public void LowerPrioritySoundIsRejectedWhenEveryVoiceIsMoreImportant()
    {
        FakeAudioDevice device = new();
        using AudioSystem audio = CreateSystem(device, maxVoices: 1);
        AudioClipData clip = MonoClip();
        SoundHandle first = audio.PlayOneShot(clip, priority: 200);

        SoundHandle rejected = audio.PlayOneShot(clip, priority: 100);

        Assert.True(rejected.IsNone);
        Assert.True(audio.IsPlaying(first));
    }

    [Fact]
    public void StaleHandlesDoNotControlAReusedVoice()
    {
        FakeAudioDevice device = new();
        using AudioSystem audio = CreateSystem(device, maxVoices: 1);
        AudioClipData clip = MonoClip();
        SoundHandle stale = audio.PlayOneShot(clip, volume: 0.8, priority: 100);
        SoundHandle current = audio.PlayOneShot(clip, volume: 1.0, priority: 200);

        audio.SetVolume(stale, 0.1);
        audio.SetPitch(stale, 0.5);
        audio.Stop(stale);

        Assert.True(audio.IsPlaying(current));
        Assert.Equal(1.0, device.Voices[current.Id].Gain);
        Assert.Equal(1.0, device.Voices[current.Id].Pitch);
    }

    [Fact]
    public void FinishedVoicesAreReclaimedInUpdate()
    {
        FakeAudioDevice device = new();
        using AudioSystem audio = CreateSystem(device, maxVoices: 1);
        EcsWorld world = new();
        AudioClipData clip = MonoClip();
        SoundHandle first = audio.PlayOneShot(clip, priority: 200);
        device.Voices[first.Id].Playing = false;

        audio.Update(world, _ => clip);
        SoundHandle second = audio.PlayOneShot(clip, priority: 100);

        Assert.False(second.IsNone);
        Assert.Equal(first.Id, second.Id);
    }

    [Fact]
    public void PlayOnStartStartsOnceAndSourceChangesArePushed()
    {
        FakeAudioDevice device = new();
        using AudioSystem audio = CreateSystem(device, masterVolume: 0.5);
        AudioClipData clip = MonoClip();
        EcsWorld world = new();
        Entity entity = world.CreateEntity();
        TransformComponent transform = new() { Position = new Vector3(1.0, 2.0, 3.0) };
        AudioSourceComponent source = new()
        {
            ClipAssetId = "clip",
            PlayOnStart = true,
            Loop = true,
            Volume = 0.8,
            Pitch = 1.2,
            MinDistance = 2.0,
            MaxDistance = 20.0,
            Priority = 90
        };
        world.AddComponent(entity, transform);
        world.AddComponent(entity, source);

        audio.Update(world, _ => clip);
        audio.Update(world, _ => clip);

        FakeAudioDevice.FakeVoice voice = device.Voices.Values.Single(v => v.PlayCount > 0);
        Assert.Equal(1, voice.PlayCount);
        Assert.Equal(0.4, voice.Gain);
        Assert.Equal(1.2, voice.Pitch);
        Assert.True(voice.Looping);
        Assert.Equal(new Vector3(1.0, 2.0, 3.0), voice.Position);
        Assert.Equal(2.0, voice.MinDistance);
        Assert.Equal(20.0, voice.MaxDistance);

        source.Volume = 1.0;
        source.Pitch = 0.8;
        transform.Position = new Vector3(4.0, 5.0, 6.0);
        audio.Update(world, _ => clip);

        Assert.Equal(0.5, voice.Gain);
        Assert.Equal(0.8, voice.Pitch);
        Assert.Equal(new Vector3(4.0, 5.0, 6.0), voice.Position);
    }

    [Fact]
    public void DestroyedEntityStopsItsVoice()
    {
        FakeAudioDevice device = new();
        using AudioSystem audio = CreateSystem(device);
        AudioClipData clip = MonoClip();
        EcsWorld world = new();
        Entity entity = world.CreateEntity();
        world.AddComponent(entity, new AudioSourceComponent { ClipAssetId = "clip", PlayOnStart = true });

        audio.Update(world, _ => clip);
        int voiceId = device.Voices.Single(pair => pair.Value.PlayCount > 0).Key;
        world.DestroyEntity(entity);
        audio.Update(world, _ => clip);

        Assert.False(device.Voices[voiceId].Playing);
    }

    [Fact]
    public void PlayAndStopEntityUseTheStoredClipResolver()
    {
        FakeAudioDevice device = new();
        using AudioSystem audio = CreateSystem(device);
        AudioClipData clip = MonoClip();
        EcsWorld world = new();
        Entity entity = world.CreateEntity();
        world.AddComponent(entity, new AudioSourceComponent { ClipAssetId = "clip" });
        audio.Update(world, _ => clip);

        audio.Play(entity);
        int voiceId = device.Voices.Single(pair => pair.Value.PlayCount > 0).Key;
        Assert.True(device.Voices[voiceId].Playing);
        audio.Stop(entity);

        Assert.False(device.Voices[voiceId].Playing);
    }

    [Fact]
    public void ListenerPoseComesFromTransformWithPositiveZForward()
    {
        FakeAudioDevice device = new();
        using AudioSystem audio = CreateSystem(device);
        EcsWorld world = new();
        Entity listener = world.CreateEntity();
        world.AddComponent(listener, new TransformComponent
        {
            Position = new Vector3(2.0, 3.0, 4.0),
            RotationDegrees = new Vector3(0.0, 90.0, 0.0)
        });
        world.AddComponent(listener, new AudioListenerComponent());

        audio.Update(world, _ => MonoClip());

        FakeAudioDevice.ListenerPose pose = Assert.IsType<FakeAudioDevice.ListenerPose>(device.Listener);
        Assert.Equal(new Vector3(2.0, 3.0, 4.0), pose.Position);
        Assert.True(Math.Abs(pose.Forward.X - 1.0) < 0.0001);
        Assert.True(Math.Abs(pose.Forward.Z) < 0.0001);
        Assert.True(Math.Abs(pose.Up.X) < 0.0001);
        Assert.True(Math.Abs(pose.Up.Y - 1.0) < 0.0001);
        Assert.True(Math.Abs(pose.Up.Z) < 0.0001);
    }

    [Theory]
    [InlineData(0, 1.0)]
    [InlineData(257, 1.0)]
    [InlineData(1, -0.1)]
    [InlineData(1, 4.1)]
    [InlineData(1, double.NaN)]
    public void AudioSettingsRejectInvalidValues(int maxVoices, double masterVolume)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioSettings(maxVoices, masterVolume));
    }

    private static AudioSystem CreateSystem(FakeAudioDevice device, int maxVoices = 4, double masterVolume = 1.0)
    {
        return new AudioSystem(
            new AudioSettings(maxVoices, masterVolume, AudioOutput.Silent),
            device);
    }

    private static AudioClipData MonoClip()
    {
        return new AudioClipData(1, 8000, new[] { 0.25f, 0.25f, 0.25f, 0.25f });
    }
}
