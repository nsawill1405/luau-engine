using LuauEngine.Assets;
using LuauEngine.Scene;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Audio;

public sealed partial class AudioSystem
{
    private EcsWorld? world;
    private Func<string, AudioClipData>? resolveClip;

    public void Update(EcsWorld world, Func<string, AudioClipData> resolveClip)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(resolveClip);
        this.world = world;
        this.resolveClip = resolveClip;

        ReclaimFinishedVoices();
        UpdateListener(world);

        var sourceEntities = new HashSet<Entity>();
        foreach ((Entity entity, AudioSourceComponent source) in world.Query<AudioSourceComponent>())
        {
            sourceEntities.Add(entity);
            if (source.PlayOnStart && playOnStartEntities.Add(entity) && !entityVoices.ContainsKey(entity))
            {
                StartEntityVoice(entity, source);
            }

            if (entityVoices.TryGetValue(entity, out SoundHandle handle))
            {
                ApplySourceToVoice(handle, source, world, entity);
            }
        }

        StopVoicesOutsideSources(world, sourceEntities);
    }

    public void Play(Entity entity)
    {
        ThrowIfDisposed();
        if (world == null || resolveClip == null)
        {
            throw new InvalidOperationException("AudioSystem.Update must run before Play is used.");
        }

        if (!world.TryGetComponent(entity, out AudioSourceComponent? source))
        {
            return;
        }

        if (entityVoices.TryGetValue(entity, out SoundHandle existing))
        {
            Stop(existing);
        }

        StartEntityVoice(entity, source);
    }

    public void Stop(Entity entity)
    {
        if (entityVoices.TryGetValue(entity, out SoundHandle handle))
        {
            Stop(handle);
        }
    }

    private void StartEntityVoice(Entity entity, AudioSourceComponent source)
    {
        if (world == null || resolveClip == null || string.IsNullOrWhiteSpace(source.ClipAssetId))
        {
            return;
        }

        AudioClipData clip = resolveClip(source.ClipAssetId);
        Vector3? position = null;
        if (source.Spatial)
        {
            position = world.TryGetComponent(entity, out TransformComponent? transform)
                ? transform.Position
                : Vector3.Zero;
        }

        SoundHandle handle = PlayClip(
            clip,
            position,
            source.Volume,
            source.Pitch,
            source.Priority,
            source.Loop,
            source.MinDistance,
            source.MaxDistance,
            entity);
        if (!handle.IsNone)
        {
            entityVoices[entity] = handle;
        }
    }

    private void ApplySourceToVoice(SoundHandle handle, AudioSourceComponent source, EcsWorld world, Entity entity)
    {
        VoiceSlot? slot = FindCurrentSlot(handle);
        if (slot == null)
        {
            return;
        }

        device.SetVoiceGain(slot.DeviceVoice, source.Volume * settings.MasterVolume);
        device.SetVoicePitch(slot.DeviceVoice, source.Pitch);
        device.SetVoiceLooping(slot.DeviceVoice, source.Loop);
        device.SetVoiceSpatial(slot.DeviceVoice, source.Spatial, source.MinDistance, source.MaxDistance);
        if (source.Spatial && world.TryGetComponent(entity, out TransformComponent? transform))
        {
            device.SetVoicePosition(slot.DeviceVoice, transform.Position);
        }
    }

    private void StopVoicesOutsideSources(EcsWorld world, HashSet<Entity> sourceEntities)
    {
        var missingEntities = new List<Entity>();
        foreach (Entity entity in entityVoices.Keys)
        {
            if (!world.Entities.Contains(entity) || !sourceEntities.Contains(entity))
            {
                missingEntities.Add(entity);
            }
        }

        foreach (Entity entity in missingEntities)
        {
            Stop(entity);
        }

        playOnStartEntities.RemoveWhere(entity => !world.Entities.Contains(entity));
    }

    private void UpdateListener(EcsWorld world)
    {
        foreach ((Entity _, AudioListenerComponent _, TransformComponent transform) in
                 world.Query<AudioListenerComponent, TransformComponent>())
        {
            SetListenerFromTransform(transform);
            return;
        }

        device.SetListenerPose(Vector3.Zero, new Vector3(0.0, 0.0, 1.0), new Vector3(0.0, 1.0, 0.0));
    }

    private void SetListenerFromTransform(TransformComponent transform)
    {
        System.Numerics.Quaternion rotation = Rotation.FromEulerDegrees(transform.RotationDegrees);
        NumericsVector3 forwardNumerics = NumericsVector3.Transform(NumericsVector3.UnitZ, rotation);
        NumericsVector3 upNumerics = NumericsVector3.Transform(NumericsVector3.UnitY, rotation);
        Vector3 forward = new(forwardNumerics.X, forwardNumerics.Y, forwardNumerics.Z);
        Vector3 up = new(upNumerics.X, upNumerics.Y, upNumerics.Z);
        device.SetListenerPose(transform.Position, forward, up);
    }
}
