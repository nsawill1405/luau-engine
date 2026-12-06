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
            if (!TryResolveAnimation(animator, out SpriteAnimationData? animation))
            {
                continue;
            }

            SpriteAnimationData resolvedAnimation = animation!;
            if (!string.IsNullOrEmpty(animator.ActiveState) &&
                TryEvaluateTransition(animator, resolvedAnimation, out SpriteAnimationStateData? nextState))
            {
                SpriteAnimationClipData? transitionClip = ResolveClip(resolvedAnimation, nextState!.Clip);
                if (transitionClip is not null)
                {
                    ActivateState(animator, nextState, transitionClip);
                }
            }

            if (!animator.RuntimePlaying || animator.Speed <= 0.0)
            {
                continue;
            }

            SpriteAnimationClipData? clip = ResolveClip(resolvedAnimation, animator.ActiveClip);
            if (clip is null)
            {
                continue;
            }

            double stateSpeed = 1.0;
            if (!string.IsNullOrEmpty(animator.ActiveState))
            {
                SpriteAnimationStateData? state = ResolveState(resolvedAnimation, animator.ActiveState);
                if (state is not null)
                {
                    stateSpeed = state.Speed;
                }
            }

            animator.ActiveClipTime += fixedDeltaSeconds * animator.Speed * stateSpeed;
            double clipDuration = clip.Frames.Count / clip.FramesPerSecond;
            if (clip.Loop && animator.ActiveClipTime >= clipDuration)
            {
                animator.ActiveClipTime %= clipDuration;
            }

            int framePosition = (int)Math.Floor(animator.ActiveClipTime * clip.FramesPerSecond);
            if (framePosition >= clip.Frames.Count)
            {
                framePosition = clip.Frames.Count - 1;
                if (!clip.Loop)
                {
                    animator.RuntimePlaying = false;
                    animator.FinishedClip = clip.Name;
                    animator.RuntimeParameters["finished"] = 1.0;
                }
            }

            animator.ActiveFrame = clip.Frames[framePosition];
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

            animator.ActiveClipTime = 0.0;
            animator.RuntimePlaying = animator.AutoPlay;
            if (!TryResolveAnimation(animator, out SpriteAnimationData? animation))
            {
                animator.ActiveClip = animator.InitialClip;
                continue;
            }

            SpriteAnimationData resolvedAnimation = animation!;
            SpriteAnimationStateData? initialState = ResolveState(resolvedAnimation, animator.InitialClip);
            bool useFirstState = initialState is null &&
                resolvedAnimation.States.Count > 0 &&
                string.IsNullOrWhiteSpace(animator.InitialClip);
            if (useFirstState)
            {
                initialState = resolvedAnimation.States[0];
            }

            if (initialState is not null)
            {
                SpriteAnimationClipData? stateClip = ResolveClip(resolvedAnimation, initialState.Clip);
                if (stateClip is not null)
                {
                    ActivateState(animator, initialState, stateClip);
                    continue;
                }
            }

            animator.ActiveClip = animator.InitialClip;
            SpriteAnimationClipData? clip = ResolveClip(resolvedAnimation, animator.ActiveClip);
            if (clip is not null)
            {
                if (string.IsNullOrEmpty(animator.ActiveClip))
                {
                    animator.ActiveClip = clip.Name;
                }

                animator.ActiveFrame = clip.Frames[0];
            }
        }
    }

    private bool TryResolveAnimation(SpriteAnimatorComponent animator, out SpriteAnimationData? animation)
    {
        animation = null;
        if (assets is null ||
            !Guid.TryParseExact(animator.AnimationAssetId, "D", out Guid guid) ||
            guid == Guid.Empty)
        {
            return false;
        }

        try
        {
            animation = assets.Load<SpriteAnimationData>(new AssetId(guid));
            return true;
        }
        catch (Exception exception) when (exception is KeyNotFoundException
            or InvalidOperationException
            or AssetImportException
            or IOException
            or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool TryEvaluateTransition(
        SpriteAnimatorComponent animator,
        SpriteAnimationData animation,
        out SpriteAnimationStateData? nextState)
    {
        nextState = null;
        foreach (SpriteAnimationTransitionData transition in animation.Transitions)
        {
            if (transition.From != "*" && transition.From != animator.ActiveState)
            {
                continue;
            }

            if (transition.To == animator.ActiveState)
            {
                continue;
            }

            animator.RuntimeParameters.TryGetValue(transition.Parameter, out double value);
            bool passes = transition.Condition switch
            {
                SpriteAnimationTransitionCondition.Greater => value > transition.Value,
                SpriteAnimationTransitionCondition.Less => value < transition.Value,
                SpriteAnimationTransitionCondition.Equal => Math.Abs(value - transition.Value) < 0.000001,
                SpriteAnimationTransitionCondition.NotEqual => Math.Abs(value - transition.Value) >= 0.000001,
                _ => false
            };
            if (!passes)
            {
                continue;
            }

            nextState = ResolveState(animation, transition.To);
            return nextState is not null;
        }

        return false;
    }

    internal static void ActivateState(
        SpriteAnimatorComponent animator,
        SpriteAnimationStateData state,
        SpriteAnimationClipData clip)
    {
        animator.ActiveState = state.Name;
        animator.ActiveClip = clip.Name;
        animator.ActiveClipTime = 0.0;
        animator.ActiveFrame = clip.Frames[0];
        animator.RuntimePlaying = true;
        animator.FinishedClip = string.Empty;
        animator.RuntimeParameters["finished"] = 0.0;
    }

    internal static SpriteAnimationStateData? ResolveState(SpriteAnimationData data, string stateName)
    {
        if (string.IsNullOrWhiteSpace(stateName))
        {
            return data.States.Count > 0 ? data.States[0] : null;
        }

        return data.States.FirstOrDefault(
            state => string.Equals(state.Name, stateName, StringComparison.Ordinal));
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
