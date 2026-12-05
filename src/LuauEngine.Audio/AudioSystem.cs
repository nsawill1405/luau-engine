using LuauEngine.Assets;
using LuauEngine.Scene;

namespace LuauEngine.Audio;

public sealed partial class AudioSystem : IDisposable
{
    private readonly AudioSettings settings;
    private readonly IAudioDevice device;
    private readonly List<VoiceSlot> voices = new();
    private readonly Dictionary<Entity, SoundHandle> entityVoices = new();
    private readonly HashSet<Entity> playOnStartEntities = new();
    private readonly HashSet<int> openBuffers = new();
    private readonly AudioClipBufferCache clipBuffers;
    private long nextStartSequence;
    private bool disposed;

    public AudioSystem(AudioSettings settings)
        : this(settings, new OpenAlAudioDevice(settings.Output))
    {
    }

    internal AudioSystem(AudioSettings settings, IAudioDevice device)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(device);
        this.settings = settings;
        this.device = device;
        clipBuffers = new AudioClipBufferCache(device);

        for (int voiceId = 1; voiceId <= settings.MaxVoices; voiceId++)
        {
            int deviceVoice = device.CreateVoice();
            voices.Add(new VoiceSlot(voiceId, deviceVoice));
        }
    }

    public SoundHandle PlayOneShot(
        AudioClipData clip,
        Vector3? position = null,
        double volume = 1.0,
        double pitch = 1.0,
        int priority = 128)
    {
        ThrowIfDisposed();
        return PlayClip(
            clip,
            position,
            volume,
            pitch,
            priority,
            looping: false,
            minDistance: 1.0,
            maxDistance: 50.0,
            entity: null);
    }

    public bool IsPlaying(SoundHandle handle)
    {
        VoiceSlot? slot = FindCurrentSlot(handle);
        return slot != null && device.IsVoicePlaying(slot.DeviceVoice);
    }

    public void Stop(SoundHandle handle)
    {
        VoiceSlot? slot = FindCurrentSlot(handle);
        if (slot != null)
        {
            StopSlot(slot);
        }
    }

    public void SetVolume(SoundHandle handle, double volume)
    {
        VoiceSlot? slot = FindCurrentSlot(handle);
        if (slot == null)
        {
            return;
        }

        slot.Volume = volume;
        device.SetVoiceGain(slot.DeviceVoice, volume * settings.MasterVolume);
    }

    public void SetPitch(SoundHandle handle, double pitch)
    {
        VoiceSlot? slot = FindCurrentSlot(handle);
        if (slot == null)
        {
            return;
        }

        slot.Pitch = pitch;
        device.SetVoicePitch(slot.DeviceVoice, pitch);
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        foreach (VoiceSlot slot in voices)
        {
            device.StopVoice(slot.DeviceVoice);
            device.DeleteVoice(slot.DeviceVoice);
        }

        foreach (int buffer in openBuffers)
        {
            device.DeleteBuffer(buffer);
        }

        openBuffers.Clear();
        device.Dispose();
        disposed = true;
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
    }

    private sealed class VoiceSlot
    {
        public VoiceSlot(int id, int deviceVoice)
        {
            Id = id;
            DeviceVoice = deviceVoice;
        }

        public int Id { get; }

        public int DeviceVoice { get; }

        public int Generation { get; set; }

        public bool Occupied { get; set; }

        public int Priority { get; set; }

        public long StartSequence { get; set; }

        public Entity? Entity { get; set; }

        public double Volume { get; set; }

        public double Pitch { get; set; }
    }
}
