using LuauEngine.Assets;
using LuauEngine.Scene;
using Vector2 = System.Numerics.Vector2;
using Vector4 = System.Numerics.Vector4;

namespace LuauEngine.Rendering;

public static partial class SceneRenderExtractor
{
    private const string SpriteAnimationKind = "sprite animation";

    private static List<RenderSprite> ExtractSpriteAnimations(ExtractionContext context, double elapsedSeconds)
    {
        List<RenderSprite> sprites = new();
        foreach (Entity entity in context.Entities)
        {
            if (!context.World.TryGetComponent(entity, out SpriteAnimatorComponent? animator) ||
                !IsDrawable(context, entity))
            {
                continue;
            }

            string objectName = context.NameOf(entity);
            if (!context.Assets.TryLoad(
                    SpriteAnimationKind,
                    animator.AnimationAssetId,
                    out AssetId animationId,
                    out SpriteAnimationData animation,
                    out string animationProblem))
            {
                context.Warn(objectName, animationProblem, "the sprite animation is not drawn");
                continue;
            }

            if (animation.Texture is not AssetId textureId)
            {
                context.Warn(objectName, "uses a sprite animation with no texture", "it is not drawn");
                continue;
            }

            if (!context.Assets.TryLoad("texture", textureId, out TextureData texture, out string textureProblem))
            {
                context.Warn(objectName, textureProblem, "the sprite animation is not drawn");
                continue;
            }

            string clipName = !string.IsNullOrEmpty(animator.ActiveClip)
                ? animator.ActiveClip
                : animator.InitialClip;
            double stateSpeed = 1.0;
            if (string.IsNullOrEmpty(animator.ActiveClip))
            {
                SpriteAnimationStateData? state = ResolveAnimationState(animation, animator.InitialClip);
                if (state is not null)
                {
                    clipName = state.Clip;
                    stateSpeed = state.Speed;
                }
            }

            SpriteAnimationClipData? clip = ResolveAnimationClip(animation, clipName);
            if (clip is null)
            {
                context.Warn(objectName, "uses missing animation clip '" + clipName + "'", "it is not drawn");
                continue;
            }

            int frame = ChooseAnimationFrame(animator, clip, stateSpeed, elapsedSeconds);
            int columns = AnimationFrameColumns(animation, texture.Width);
            int rows = AnimationFrameRows(animation, texture.Height);
            int frameCount = columns * rows;
            if (frameCount <= 0)
            {
                context.Warn(objectName, "uses an animation texture smaller than one frame", "it is not drawn");
                continue;
            }

            if (frame < 0 || frame >= frameCount)
            {
                context.Warn(
                    objectName,
                    "uses animation frame " + frame + " outside its texture atlas",
                    "that frame is not drawn");
                continue;
            }

            int column = frame % columns;
            int row = frame / columns;
            Vector4 sourceRect = AnimationFrameSourceRect(animation, texture, column, row);
            WorldPose pose = context.Poses[entity];
            Vector2 size = new(
                animation.FrameWidth / SpritePixelsPerWorldUnit,
                animation.FrameHeight / SpritePixelsPerWorldUnit);
            RenderSprite sprite = new(
                textureId,
                texture,
                pose.World,
                animator.SortingOrder,
                size)
            {
                SourceRect = sourceRect
            };
            sprites.Add(sprite);
        }

        return sprites;
    }

    internal static SpriteAnimationClipData? ResolveAnimationClip(SpriteAnimationData animation, string clipName)
    {
        if (string.IsNullOrWhiteSpace(clipName))
        {
            return animation.Clips.Count > 0 ? animation.Clips[0] : null;
        }

        return animation.Clips.FirstOrDefault(
            clip => string.Equals(clip.Name, clipName, StringComparison.Ordinal));
    }

    private static SpriteAnimationStateData? ResolveAnimationState(SpriteAnimationData animation, string stateName)
    {
        if (animation.States.Count == 0)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(stateName))
        {
            return animation.States[0];
        }

        return animation.States.FirstOrDefault(
            state => string.Equals(state.Name, stateName, StringComparison.Ordinal));
    }

    private static int ChooseAnimationFrame(
        SpriteAnimatorComponent animator,
        SpriteAnimationClipData clip,
        double stateSpeed,
        double elapsedSeconds)
    {
        if (!string.IsNullOrEmpty(animator.ActiveClip))
        {
            return animator.ActiveFrame;
        }

        if (!animator.AutoPlay || animator.Speed <= 0.0)
        {
            return clip.Frames[0];
        }

        double framePosition = Math.Floor(elapsedSeconds * clip.FramesPerSecond * animator.Speed * stateSpeed);
        int index;
        if (clip.Loop)
        {
            index = (int)(framePosition % clip.Frames.Count);
        }
        else
        {
            index = (int)Math.Min(framePosition, clip.Frames.Count - 1);
        }

        return clip.Frames[index];
    }

    private static int AnimationFrameColumns(SpriteAnimationData animation, int textureWidth)
    {
        int stride = animation.FrameWidth + animation.Spacing;
        if (stride <= 0 || textureWidth < animation.Margin + animation.FrameWidth)
        {
            return 0;
        }

        return 1 + ((textureWidth - animation.Margin - animation.FrameWidth) / stride);
    }

    private static int AnimationFrameRows(SpriteAnimationData animation, int textureHeight)
    {
        int stride = animation.FrameHeight + animation.Spacing;
        if (stride <= 0 || textureHeight < animation.Margin + animation.FrameHeight)
        {
            return 0;
        }

        return 1 + ((textureHeight - animation.Margin - animation.FrameHeight) / stride);
    }

    private static Vector4 AnimationFrameSourceRect(
        SpriteAnimationData animation,
        TextureData texture,
        int column,
        int row)
    {
        float x = animation.Margin + (column * (animation.FrameWidth + animation.Spacing));
        float top = animation.Margin + (row * (animation.FrameHeight + animation.Spacing));
        float u = x / texture.Width;
        float width = (float)animation.FrameWidth / texture.Width;
        float height = (float)animation.FrameHeight / texture.Height;
        float v = 1f - ((top + animation.FrameHeight) / texture.Height);
        return new Vector4(u, v, width, height);
    }
}
