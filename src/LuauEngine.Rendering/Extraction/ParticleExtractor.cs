using LuauEngine.Assets;
using LuauEngine.Scene;
using Vector2 = System.Numerics.Vector2;
using Vector3 = System.Numerics.Vector3;
using Vector4 = System.Numerics.Vector4;
using Matrix4x4 = System.Numerics.Matrix4x4;
using Quaternion = System.Numerics.Quaternion;

namespace LuauEngine.Rendering;

// particles are evaluated analytically from the emitter settings and the frame clock,
// so identical inputs always produce identical sprites: no simulation state anywhere
internal static class ParticleExtractor
{
    public static readonly object SoftParticleKey = new();

    private const int SoftTextureSize = 32;

    public static TextureData SoftParticleTexture { get; } = BuildSoftParticleTexture();

    public static List<RenderSprite> ExtractParticles(
        ExtractionContext context,
        Quaternion cameraRotation,
        double elapsedSeconds)
    {
        List<RenderSprite> sprites = new();
        foreach (Entity entity in context.Entities)
        {
            if (!context.World.TryGetComponent(entity, out ParticleEmitterComponent? emitter))
            {
                continue;
            }

            if (!emitter.Enabled || emitter.EmissionRate <= 0.0)
            {
                continue;
            }

            WorldPose pose = context.Poses[entity];
            Vector3 coneAxis = Vector3.TransformNormal(Vector3.UnitY, pose.World);
            float coneAxisLength = coneAxis.Length();
            if (coneAxisLength < 0.0001f)
            {
                coneAxis = Vector3.UnitY;
            }
            else
            {
                coneAxis /= coneAxisLength;
            }

            Vector3 startColor = ParseColor(context, entity, emitter.StartColor, new Vector3(1f, 0.88f, 0.4f));
            Vector3 endColor = ParseColor(context, entity, emitter.EndColor, new Vector3(1f, 0.33f, 0f));
            EmitActiveParticles(
                context, entity, emitter, pose, coneAxis, startColor, endColor,
                cameraRotation, elapsedSeconds, sprites);
        }

        return sprites;
    }

    private static void EmitActiveParticles(
        ExtractionContext context,
        Entity entity,
        ParticleEmitterComponent emitter,
        WorldPose pose,
        Vector3 coneAxis,
        Vector3 startColor,
        Vector3 endColor,
        Quaternion cameraRotation,
        double elapsedSeconds,
        List<RenderSprite> sprites)
    {
        double step = 1.0 / emitter.EmissionRate;
        long newestIndex = (long)Math.Floor(elapsedSeconds * emitter.EmissionRate);
        int activeLimit = Math.Min(emitter.MaxParticles, (int)Math.Ceiling(emitter.Lifetime * emitter.EmissionRate));
        float speed = (float)emitter.Speed;
        float gravity = (float)emitter.Gravity;
        float spreadRadians = (float)(emitter.SpreadDegrees * Math.PI / 180.0);
        BuildConeBasis(coneAxis, out Vector3 tangent, out Vector3 bitangent);

        for (int count = 0; count < activeLimit; count++)
        {
            long spawnIndex = newestIndex - count;
            if (spawnIndex < 0)
            {
                break;
            }

            double age = elapsedSeconds - (spawnIndex * step);
            if (age < 0.0 || age >= emitter.Lifetime)
            {
                continue;
            }

            float ageSeconds = (float)age;
            float t = ageSeconds / (float)emitter.Lifetime;
            Vector3 direction = HashDirection(entity.Id, spawnIndex, coneAxis, tangent, bitangent, spreadRadians);
            Vector3 position = pose.Position
                + (direction * (speed * ageSeconds))
                + new Vector3(0f, 0.5f * gravity * ageSeconds * ageSeconds, 0f);
            float size = Lerp((float)emitter.StartSize, (float)emitter.EndSize, t);
            Vector3 color = Vector3.Lerp(startColor, endColor, t);
            float alpha = 1f - t;

            Matrix4x4 world = Matrix4x4.CreateFromQuaternion(cameraRotation) * Matrix4x4.CreateTranslation(position);
            sprites.Add(new RenderSprite(
                SoftParticleKey,
                SoftParticleTexture,
                world,
                0,
                new Vector2(size, size))
            {
                Tint = new Vector4(color, alpha)
            });
        }
    }

    // a unit vector inside the spread cone, stable for a given entity and spawn index
    private static Vector3 HashDirection(
        int entityId,
        long spawnIndex,
        Vector3 coneAxis,
        Vector3 tangent,
        Vector3 bitangent,
        float spreadRadians)
    {
        unchecked
        {
            ulong hash = (ulong)entityId * 0x9E3779B97F4A7C15UL;
            hash ^= (ulong)spawnIndex * 0xC2B2AE3D27D4EB4FUL;
            hash *= 0xFF51AFD7ED558CCDUL;
            hash ^= hash >> 33;
            float first = (hash & 0xFFFFFF) / 16777216f;
            hash *= 0xC4CEB9FE1A85EC53UL;
            hash ^= hash >> 29;
            float second = (hash & 0xFFFFFF) / 16777216f;
            float cosCone = MathF.Cos(spreadRadians);
            float cosTheta = cosCone + ((1f - cosCone) * first);
            float sinTheta = MathF.Sqrt(Math.Max(1f - (cosTheta * cosTheta), 0f));
            float phi = second * 2f * MathF.PI;
            Vector3 radial = (tangent * MathF.Cos(phi) * sinTheta) + (bitangent * MathF.Sin(phi) * sinTheta);
            return (coneAxis * cosTheta) + radial;
        }
    }

    private static void BuildConeBasis(Vector3 coneAxis, out Vector3 tangent, out Vector3 bitangent)
    {
        Vector3 helper = Math.Abs(coneAxis.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
        tangent = Vector3.Normalize(Vector3.Cross(helper, coneAxis));
        bitangent = Vector3.Cross(coneAxis, tangent);
    }

    private static Vector3 ParseColor(
        ExtractionContext context,
        Entity entity,
        string text,
        Vector3 fallback)
    {
        if (HexColor.TryParse(text, out Vector3 color))
        {
            return color;
        }

        context.Warn(context.NameOf(entity), "has an invalid particle color '" + text + "'", "using the default");
        return fallback;
    }

    private static float Lerp(float start, float end, float t)
    {
        return start + ((end - start) * t);
    }

    // soft radial glow: alpha falls off as (1 - r^2)^2 so edges feather to nothing
    private static TextureData BuildSoftParticleTexture()
    {
        byte[] pixels = new byte[SoftTextureSize * SoftTextureSize * 4];
        float half = SoftTextureSize / 2f;
        for (int y = 0; y < SoftTextureSize; y++)
        {
            for (int x = 0; x < SoftTextureSize; x++)
            {
                float dx = ((x + 0.5f) - half) / half;
                float dy = ((y + 0.5f) - half) / half;
                float radiusSquared = (dx * dx) + (dy * dy);
                float falloff = Math.Clamp(1f - radiusSquared, 0f, 1f);
                byte alpha = (byte)Math.Round(falloff * falloff * 255f);
                int offset = ((y * SoftTextureSize) + x) * 4;
                pixels[offset] = 255;
                pixels[offset + 1] = 255;
                pixels[offset + 2] = 255;
                pixels[offset + 3] = alpha;
            }
        }

        return new TextureData(SoftTextureSize, SoftTextureSize, pixels);
    }
}
