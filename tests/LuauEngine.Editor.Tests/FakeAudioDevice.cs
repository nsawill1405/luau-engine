using LuauEngine.Audio;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Tests;

internal sealed class FakeAudioDevice : IAudioDevice
{
    private int nextBufferId = 1;
    private int nextVoiceId = 1;

    public Dictionary<int, FakeBuffer> Buffers { get; } = new();

    public Dictionary<int, FakeVoice> Voices { get; } = new();

    public ListenerPose? Listener { get; private set; }

    public bool Disposed { get; private set; }

    public int CreateBuffer(short[] samples, int channels, int sampleRate)
    {
        int id = nextBufferId++;
        Buffers[id] = new FakeBuffer(samples, channels, sampleRate);
        return id;
    }

    public void DeleteBuffer(int buffer)
    {
        Buffers.Remove(buffer);
    }

    public int CreateVoice()
    {
        int id = nextVoiceId++;
        Voices[id] = new FakeVoice();
        return id;
    }

    public void DeleteVoice(int voice)
    {
        Voices.Remove(voice);
    }

    public void AttachBuffer(int voice, int buffer)
    {
        Voices[voice].AttachedBuffer = buffer;
    }

    public void SetVoicePosition(int voice, Vector3 position)
    {
        Voices[voice].Position = position;
    }

    public void SetVoiceGain(int voice, double gain)
    {
        Voices[voice].Gain = gain;
    }

    public void SetVoicePitch(int voice, double pitch)
    {
        Voices[voice].Pitch = pitch;
    }

    public void SetVoiceLooping(int voice, bool looping)
    {
        Voices[voice].Looping = looping;
    }

    public void SetVoiceSpatial(int voice, bool spatial, double minDistance, double maxDistance)
    {
        FakeVoice fakeVoice = Voices[voice];
        fakeVoice.Spatial = spatial;
        fakeVoice.MinDistance = minDistance;
        fakeVoice.MaxDistance = maxDistance;
    }

    public void PlayVoice(int voice)
    {
        FakeVoice fakeVoice = Voices[voice];
        fakeVoice.Playing = true;
        fakeVoice.PlayCount++;
    }

    public void StopVoice(int voice)
    {
        Voices[voice].Playing = false;
    }

    public bool IsVoicePlaying(int voice)
    {
        return Voices[voice].Playing;
    }

    public void SetListenerPose(Vector3 position, Vector3 forward, Vector3 up)
    {
        Listener = new ListenerPose(position, forward, up);
    }

    public void Dispose()
    {
        Disposed = true;
    }

    internal sealed class FakeVoice
    {
        public int AttachedBuffer { get; set; }

        public Vector3 Position { get; set; }

        public double Gain { get; set; }

        public double Pitch { get; set; }

        public bool Looping { get; set; }

        public bool Spatial { get; set; }

        public double MinDistance { get; set; }

        public double MaxDistance { get; set; }

        public bool Playing { get; set; }

        public int PlayCount { get; set; }
    }

    internal sealed record FakeBuffer(short[] Samples, int Channels, int SampleRate);

    internal sealed record ListenerPose(Vector3 Position, Vector3 Forward, Vector3 Up);
}
