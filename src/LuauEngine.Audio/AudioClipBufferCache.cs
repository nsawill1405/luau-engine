using System.Runtime.CompilerServices;
using LuauEngine.Assets;

namespace LuauEngine.Audio;

internal sealed class AudioClipBufferCache
{
    private readonly ConditionalWeakTable<AudioClipData, CachedClipBuffers> cache = new();
    private readonly IAudioDevice device;

    public AudioClipBufferCache(IAudioDevice device)
    {
        this.device = device;
    }

    public int GetBuffer(AudioClipData clip, bool spatial, out bool created)
    {
        CachedClipBuffers buffers = cache.GetValue(clip, _ => new CachedClipBuffers());
        bool useMono = spatial || clip.Channels == 1;
        if (useMono)
        {
            if (buffers.MonoBufferId is int monoBuffer)
            {
                created = false;
                return monoBuffer;
            }

            short[] monoSamples = AudioClipConverter.ToPcm16(clip, forceMono: true, out int monoChannels);
            int createdMono = device.CreateBuffer(monoSamples, monoChannels, clip.SampleRate);
            buffers.MonoBufferId = createdMono;
            created = true;
            return createdMono;
        }

        if (buffers.StereoBufferId is int stereoBuffer)
        {
            created = false;
            return stereoBuffer;
        }

        short[] stereoSamples = AudioClipConverter.ToPcm16(clip, forceMono: false, out int stereoChannels);
        int createdStereo = device.CreateBuffer(stereoSamples, stereoChannels, clip.SampleRate);
        buffers.StereoBufferId = createdStereo;
        created = true;
        return createdStereo;
    }

    private sealed class CachedClipBuffers
    {
        public int? MonoBufferId { get; set; }

        public int? StereoBufferId { get; set; }
    }
}
