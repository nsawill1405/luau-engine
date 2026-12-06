using LuauEngine.Assets;
using LuauEngine.Scene;
using LuauEngine.Scripting;

namespace LuauEngine.Gameplay;

public sealed partial class ScriptGameSystem
{
    private void RegisterAnimationApi()
    {
        runtime.Register("animation", "play", call =>
        {
            if (!TryGetSpriteAnimator(call, "animation.play", out SpriteAnimatorComponent? animator, out int error))
            {
                return error;
            }

            string clipName = call.GetString(2);
            if (string.IsNullOrWhiteSpace(clipName))
            {
                return call.Error("animation.play: clip name cannot be empty.");
            }

            if (!TryFindAnimationClip(animator!, clipName, out SpriteAnimationClipData? clip, out string clipError))
            {
                return call.Error("animation.play: " + clipError);
            }

            animator!.ActiveClip = clip!.Name;
            animator.ActiveClipTime = 0.0;
            animator.ActiveFrame = clip.Frames[0];
            animator.RuntimePlaying = true;
            return 0;
        });

        runtime.Register("animation", "pause", call =>
        {
            if (!TryGetSpriteAnimator(call, "animation.pause", out SpriteAnimatorComponent? animator, out int error))
            {
                return error;
            }

            animator!.RuntimePlaying = false;
            return 0;
        });

        runtime.Register("animation", "resume", call =>
        {
            if (!TryGetSpriteAnimator(call, "animation.resume", out SpriteAnimatorComponent? animator, out int error))
            {
                return error;
            }

            animator!.RuntimePlaying = true;
            return 0;
        });

        runtime.Register("animation", "stop", call =>
        {
            if (!TryGetSpriteAnimator(call, "animation.stop", out SpriteAnimatorComponent? animator, out int error))
            {
                return error;
            }

            animator!.ActiveClipTime = 0.0;
            animator.RuntimePlaying = false;
            if (TryFindAnimationClip(animator, animator.ActiveClip, out SpriteAnimationClipData? clip, out _))
            {
                animator.ActiveFrame = clip!.Frames[0];
            }

            return 0;
        });

        runtime.Register("animation", "set_speed", call =>
        {
            if (!TryGetSpriteAnimator(call, "animation.set_speed", out SpriteAnimatorComponent? animator, out int error))
            {
                return error;
            }

            double speed = call.GetNumber(2);
            if (!double.IsFinite(speed) || speed < 0.0)
            {
                return call.Error("animation.set_speed: speed must be finite and non-negative.");
            }

            animator!.Speed = speed;
            return 0;
        });

        runtime.Register("animation", "current_clip", call =>
        {
            if (!TryGetSpriteAnimator(call, "animation.current_clip", out SpriteAnimatorComponent? animator, out int error))
            {
                return error;
            }

            string clipName = !string.IsNullOrEmpty(animator!.ActiveClip)
                ? animator.ActiveClip
                : animator.InitialClip;
            return call.Return(clipName);
        });

        runtime.Register("animation", "current_frame", call =>
        {
            if (!TryGetSpriteAnimator(call, "animation.current_frame", out SpriteAnimatorComponent? animator, out int error))
            {
                return error;
            }

            return call.Return(animator!.ActiveFrame);
        });

        runtime.Register("animation", "is_playing", call =>
        {
            if (!TryGetSpriteAnimator(call, "animation.is_playing", out SpriteAnimatorComponent? animator, out int error))
            {
                return error;
            }

            return call.Return(animator!.RuntimePlaying);
        });
    }

    private bool TryGetSpriteAnimator(
        LuauCall call,
        string functionName,
        out SpriteAnimatorComponent? animator,
        out int error)
    {
        animator = null;
        if (!TryGetEntityArgument(call, functionName, 1, out Entity entity, out error))
        {
            return false;
        }

        if (!RequireContext().World.TryGetComponent(entity, out animator))
        {
            error = call.Error(functionName + ": entity " + entity.Id + " does not exist or has no sprite animator.");
            return false;
        }

        error = 0;
        return true;
    }

    private bool TryFindAnimationClip(
        SpriteAnimatorComponent animator,
        string clipName,
        out SpriteAnimationClipData? clip,
        out string error)
    {
        clip = null;
        if (assets is null)
        {
            error = "no asset project is loaded.";
            return false;
        }

        if (!Guid.TryParseExact(animator.AnimationAssetId, "D", out Guid guid) || guid == Guid.Empty)
        {
            error = "the animator has no valid sprite animation asset.";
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
            error = "could not load the sprite animation asset: " + exception.Message;
            return false;
        }

        clip = data.Clips.FirstOrDefault(
            candidate => string.Equals(candidate.Name, clipName, StringComparison.Ordinal));
        if (clip is null)
        {
            error = "clip '" + clipName + "' does not exist.";
            return false;
        }

        error = string.Empty;
        return true;
    }
}
