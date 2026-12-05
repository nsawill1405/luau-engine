using LuauEngine.Assets;
using LuauEngine.Audio;

namespace LuauEngine.StackValidation;

internal static class OpenAlAudioValidation
{
    private const string Name = "OpenAL audio";
    private const int SampleRate = 44100;
    private const double ToneSeconds = 0.1;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    public static ValidationResult Run()
    {
        try
        {
            using AudioSystem audio = new(new AudioSettings(Output: AudioOutput.Silent));
            AudioClipData clip = GenerateTone();
            SoundHandle handle = audio.PlayOneShot(clip);
            if (handle.IsNone)
            {
                return ValidationResult.Fail(Name, "silent voice was rejected");
            }

            bool finished = WaitUntilFinished(audio, handle);
            string details = finished
                ? "silent null backend played a 0.1 s 440 Hz clip to completion"
                : "silent null backend did not finish the clip within 2 s";
            return finished
                ? ValidationResult.Pass(Name, details)
                : ValidationResult.Fail(Name, details);
        }
        catch (Exception exception)
        {
            return ValidationResult.Fail(Name, exception.Message);
        }
    }

    private static AudioClipData GenerateTone()
    {
        int frameCount = (int)(SampleRate * ToneSeconds);
        float[] samples = new float[frameCount];
        for (int frame = 0; frame < frameCount; frame++)
        {
            double phase = 2.0 * Math.PI * 440.0 * frame / SampleRate;
            samples[frame] = (float)(Math.Sin(phase) * 0.25);
        }

        return new AudioClipData(1, SampleRate, samples);
    }

    private static bool WaitUntilFinished(AudioSystem audio, SoundHandle handle)
    {
        DateTime deadline = DateTime.UtcNow + Timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (!audio.IsPlaying(handle))
            {
                return true;
            }

            Thread.Sleep(10);
        }

        return !audio.IsPlaying(handle);
    }
}
