using LuauEngine.Assets;
using LuauEngine.Audio;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class OpenAlAudioTests
{
    [Fact]
    public void SilentOpenAlPlaysAShortClipToCompletion()
    {
        using AudioSystem audio = new(new AudioSettings(Output: AudioOutput.Silent));
        AudioClipData clip = GenerateTone(seconds: 0.1);
        SoundHandle handle = audio.PlayOneShot(clip);

        bool finished = WaitUntil(() => !audio.IsPlaying(handle), TimeSpan.FromSeconds(2));

        Assert.False(handle.IsNone);
        Assert.True(finished, "The silent OpenAL clip did not finish within two seconds.");
    }

    [Fact]
    public void SilentOpenAlStopEndsPlayback()
    {
        using AudioSystem audio = new(new AudioSettings(Output: AudioOutput.Silent));
        SoundHandle handle = audio.PlayOneShot(GenerateTone(seconds: 1.0));

        audio.Stop(handle);

        Assert.False(audio.IsPlaying(handle));
    }

    [Fact]
    public void SilentOpenAlDevicesCanBeDisposedAndReopened()
    {
        using (AudioSystem first = new(new AudioSettings(Output: AudioOutput.Silent)))
        {
            Assert.False(first.PlayOneShot(GenerateTone(seconds: 0.05)).IsNone);
        }

        using AudioSystem second = new(new AudioSettings(Output: AudioOutput.Silent));
        Assert.False(second.PlayOneShot(GenerateTone(seconds: 0.05)).IsNone);
    }

    private static AudioClipData GenerateTone(double seconds)
    {
        const int sampleRate = 44100;
        int frameCount = (int)(sampleRate * seconds);
        float[] samples = new float[frameCount];
        for (int frame = 0; frame < frameCount; frame++)
        {
            double phase = 2.0 * Math.PI * 440.0 * frame / sampleRate;
            samples[frame] = (float)(Math.Sin(phase) * 0.25);
        }

        return new AudioClipData(1, sampleRate, samples);
    }

    private static bool WaitUntil(Func<bool> condition, TimeSpan timeout)
    {
        DateTime deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return true;
            }

            Thread.Sleep(10);
        }

        return condition();
    }
}
