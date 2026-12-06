using LuauEngine.Assets;
using LuauEngine.Runtime;
using LuauEngine.Scene;

namespace LuauEngine.Gameplay;

// advances sprite-sheet clips on the fixed step so playback is deterministic and survives replayed simulations
public sealed class SpriteAnimationSystem : IGameSystem
{
    private readonly AssetDatabase? assets;

    public SpriteAnimationSystem(AssetDatabase? assets)
    {
        this.assets = assets;
    }

    public void Start(GameContext context)
    {
        InitialiseMissing(context.World);
    }

    public void Update(GameContext context, double deltaSeconds)
    {
    }

    public void FixedUpdate(GameContext context, double fixedDeltaSeconds)
    {
        InitialiseMissing(context.World);
        foreach ((Entity entity, SpriteAnimatorComponent animator) in context.World.Query<SpriteAnimatorComponent>())
        {
            if (!animator.RuntimePlaying || animator.Speed <= 0.0)
            {
                continue;
            }

            if (!TryResolveClip(animator, out SpriteAnimationClipData? clip))
            {
                continue;
            }

            SpriteAnimationClipData resolvedClip = clip!;
            animator.ActiveClipTime += fixedDeltaSeconds * animator.Speed;
            double clipDuration = resolvedClip.Frames.Count / resolvedClip.FramesPerSecond;
            if (resolvedClip.Loop && animator.ActiveClipTime >= clipDuration)
            {
                animator.ActiveClipTime %= clipDuration;
            }

            int framePosition = (int)Math.Floor(animator.ActiveClipTime * resolvedClip.FramesPerSecond);
            if (framePosition >= resolvedClip.Frames.Count)
            {
                framePosition = resolvedClip.Frames.Count - 1;
                if (!resolvedClip.Loop)
                {
                    animator.RuntimePlaying = false;
                }
            }

            animator.ActiveFrame = resolvedClip.Frames[framePosition];
        }
    }

    public void Stop(GameContext context)
    {
    }

    private void InitialiseMissing(EcsWorld world)
    {
        foreach ((Entity entity, SpriteAnimatorComponent animator) in world.Query<SpriteAnimatorComponent>())
        {
            if (!string.IsNullOrEmpty(animator.ActiveClip))
            {
                continue;
            }

            animator.ActiveClip = animator.InitialClip;
            animator.ActiveClipTime = 0.0;
            animator.RuntimePlaying = animator.AutoPlay;
            if (TryResolveClip(animator, out SpriteAnimationClipData? clip))
            {
                SpriteAnimationClipData resolvedClip = clip!;
                if (string.IsNullOrEmpty(animator.ActiveClip))
                {
                    animator.ActiveClip = resolvedClip.Name;
                }

                animator.ActiveFrame = resolvedClip.Frames[0];
            }
        }
    }

    private bool TryResolveClip(
        SpriteAnimatorComponent animator,
        out SpriteAnimationClipData? clip)
    {
        clip = null;
        if (assets is null ||
            !Guid.TryParseExact(animator.AnimationAssetId, "D", out Guid guid) ||
            guid == Guid.Empty)
        {
            return false;
        }

        SpriteAnimationData data;
        try
        {
            data = assets.Load<SpriteAnimationData>(new AssetId(guid));
        }
        catch (Exception exception) when (exception is KeyNotFoundException
            or InvalidOperationException
            or AssetImportException
            or IOException
            or UnauthorizedAccessException)
        {
            return false;
        }

        clip = ResolveClip(data, animator.ActiveClip);
        return clip is not null;
    }

    internal static SpriteAnimationClipData? ResolveClip(SpriteAnimationData data, string clipName)
    {
        if (string.IsNullOrWhiteSpace(clipName))
        {
            return data.Clips.Count > 0 ? data.Clips[0] : null;
        }

        return data.Clips.FirstOrDefault(
            clip => string.Equals(clip.Name, clipName, StringComparison.Ordinal));
    }
}
