using LuauEngine.Assets;
using LuauEngine.Scene;

namespace LuauEngine.Audio;

public sealed partial class AudioSystem
{
    private SoundHandle PlayClip(
        AudioClipData clip,
        Vector3? position,
        double volume,
        double pitch,
        int priority,
        bool looping,
        double minDistance,
        double maxDistance,
        Entity? entity)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ValidatePlaybackValues(volume, pitch, priority);

        VoiceSlot? slot = AllocateVoice(priority);
        if (slot == null)
        {
            return SoundHandle.None;
        }

        bool spatial = position != null;
        int buffer = clipBuffers.GetBuffer(clip, spatial, out bool created);
        if (created)
        {
            openBuffers.Add(buffer);
        }

        slot.Generation++;
        slot.Occupied = true;
        slot.Priority = priority;
        slot.StartSequence = nextStartSequence++;
        slot.Entity = entity;
        slot.Volume = volume;
        slot.Pitch = pitch;

        device.AttachBuffer(slot.DeviceVoice, buffer);
        device.SetVoiceSpatial(slot.DeviceVoice, spatial, minDistance, maxDistance);
        device.SetVoicePosition(slot.DeviceVoice, position ?? Vector3.Zero);
        device.SetVoiceGain(slot.DeviceVoice, volume * settings.MasterVolume);
        device.SetVoicePitch(slot.DeviceVoice, pitch);
        device.SetVoiceLooping(slot.DeviceVoice, looping);
        device.PlayVoice(slot.DeviceVoice);
        return new SoundHandle(slot.Id, slot.Generation);
    }

    private VoiceSlot? AllocateVoice(int priority)
    {
        ReclaimFinishedVoices();
        foreach (VoiceSlot slot in voices)
        {
            if (!slot.Occupied)
            {
                return slot;
            }
        }

        VoiceSlot lowest = voices[0];
        foreach (VoiceSlot slot in voices)
        {
            if (slot.Priority < lowest.Priority ||
                (slot.Priority == lowest.Priority && slot.StartSequence < lowest.StartSequence))
            {
                lowest = slot;
            }
        }

        if (priority < lowest.Priority)
        {
            return null;
        }

        StopSlot(lowest);
        return lowest;
    }

    private void ReclaimFinishedVoices()
    {
        foreach (VoiceSlot slot in voices)
        {
            if (slot.Occupied && !device.IsVoicePlaying(slot.DeviceVoice))
            {
                ReleaseSlot(slot);
            }
        }
    }

    private void StopSlot(VoiceSlot slot)
    {
        device.StopVoice(slot.DeviceVoice);
        ReleaseSlot(slot);
    }

    private void ReleaseSlot(VoiceSlot slot)
    {
        device.AttachBuffer(slot.DeviceVoice, 0);
        if (slot.Entity is Entity entity &&
            entityVoices.TryGetValue(entity, out SoundHandle entityHandle) &&
            entityHandle.Id == slot.Id &&
            entityHandle.Generation == slot.Generation)
        {
            entityVoices.Remove(entity);
        }

        slot.Occupied = false;
        slot.Entity = null;
    }

    private VoiceSlot? FindCurrentSlot(SoundHandle handle)
    {
        if (handle.IsNone)
        {
            return null;
        }

        foreach (VoiceSlot slot in voices)
        {
            if (slot.Id == handle.Id && slot.Generation == handle.Generation && slot.Occupied)
            {
                return slot;
            }
        }

        return null;
    }

    private static void ValidatePlaybackValues(double volume, double pitch, int priority)
    {
        if (!double.IsFinite(volume) || volume < 0.0 || volume > 4.0)
        {
            throw new ArgumentOutOfRangeException(nameof(volume), volume, "Volume must be finite and between 0 and 4.");
        }

        if (!double.IsFinite(pitch) || pitch <= 0.0 || pitch > 4.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pitch),
                pitch,
                "Pitch must be finite and greater than 0 and at most 4.");
        }

        if (priority < 0 || priority > 255)
        {
            throw new ArgumentOutOfRangeException(nameof(priority), priority, "Priority must be between 0 and 255.");
        }
    }
}
