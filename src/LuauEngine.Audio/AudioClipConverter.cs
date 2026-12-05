using LuauEngine.Assets;

namespace LuauEngine.Audio;

internal static class AudioClipConverter
{
    public static short[] ToPcm16(AudioClipData clip, bool forceMono, out int channels)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (clip.Channels is not 1 and not 2)
        {
            throw new ArgumentException("Audio clips must have one or two channels.", nameof(clip));
        }

        if (clip.SampleRate <= 0)
        {
            throw new ArgumentException("Audio clips must have a positive sample rate.", nameof(clip));
        }

        if (clip.Samples.Length % clip.Channels != 0)
        {
            throw new ArgumentException("Audio clip sample data ends part way through a frame.", nameof(clip));
        }

        channels = forceMono ? 1 : clip.Channels;
        int frameCount = clip.Samples.Length / clip.Channels;
        short[] converted = new short[frameCount * channels];
        for (int frame = 0; frame < frameCount; frame++)
        {
            if (forceMono && clip.Channels == 2)
            {
                float left = clip.Samples[frame * 2];
                float right = clip.Samples[(frame * 2) + 1];
                converted[frame] = ConvertSample((left + right) * 0.5f);
            }
            else
            {
                for (int channel = 0; channel < channels; channel++)
                {
                    converted[(frame * channels) + channel] = ConvertSample(clip.Samples[(frame * channels) + channel]);
                }
            }
        }

        return converted;
    }

    private static short ConvertSample(float sample)
    {
        float clamped = Math.Clamp(sample, -1.0f, 1.0f);
        float scaled = clamped < 0.0f ? clamped * 32768.0f : clamped * 32767.0f;
        return (short)Math.Round(scaled, MidpointRounding.AwayFromZero);
    }
}
