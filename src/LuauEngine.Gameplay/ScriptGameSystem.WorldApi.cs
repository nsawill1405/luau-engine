using System.Globalization;
using LuauEngine.Assets;
using LuauEngine.Audio;
using LuauEngine.Runtime;
using LuauEngine.Scene;
using LuauEngine.Scripting;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Gameplay;

public sealed partial class ScriptGameSystem
{
    private const uint DefaultRaycastMask = 0xFFFFFFFF;

    private void RegisterPhysicsApi()
    {
        runtime.Register("physics", "velocity", call =>
        {
            if (!TryRequirePhysics(call, "physics.velocity", out int error))
            {
                return error;
            }

            if (!TryGetEntityArgument(call, "physics.velocity", 1, out Entity entity, out error))
            {
                return error;
            }

            return call.Return(ScriptVector.ToNumerics(physics!.GetLinearVelocity(entity)));
        });

        runtime.Register("physics", "set_velocity", call =>
        {
            if (!TryRequirePhysics(call, "physics.set_velocity", out int error))
            {
                return error;
            }

            if (!TryGetEntityArgument(call, "physics.set_velocity", 1, out Entity entity, out error))
            {
                return error;
            }

            NumericsVector3 velocity = call.GetVector(2);
            physics!.SetLinearVelocity(entity, ScriptVector.ToScene(velocity));
            return 0;
        });

        runtime.Register("physics", "impulse", call =>
        {
            if (!TryRequirePhysics(call, "physics.impulse", out int error))
            {
                return error;
            }

            if (!TryGetEntityArgument(call, "physics.impulse", 1, out Entity entity, out error))
            {
                return error;
            }

            NumericsVector3 impulse = call.GetVector(2);
            physics!.ApplyImpulse(entity, ScriptVector.ToScene(impulse));
            return 0;
        });

        runtime.Register("physics", "raycast", call =>
        {
            if (!TryRequirePhysics(call, "physics.raycast", out int error))
            {
                return error;
            }

            NumericsVector3 origin = call.GetVector(1);
            NumericsVector3 direction = call.GetVector(2);
            double maxDistance = call.GetNumber(3);
            uint mask = DefaultRaycastMask;
            if (call.ArgCount >= 4 && call.GetType(4) != LuauType.Nil)
            {
                double maskValue = call.GetNumber(4);
                if (!double.IsFinite(maskValue) || maskValue < 0.0 || maskValue > uint.MaxValue)
                {
                    return call.Error("physics.raycast: argument 4 must be a non-negative integer layer mask.");
                }

                mask = (uint)maskValue;
            }

            bool hit = physics!.Raycast(
                ScriptVector.ToScene(origin),
                ScriptVector.ToScene(direction),
                maxDistance,
                mask,
                out LuauEngine.Physics.RaycastHit raycastHit);
            if (!hit)
            {
                return call.ReturnNil();
            }

            call.PushNumber(raycastHit.Entity.Id);
            call.PushVector(ScriptVector.ToNumerics(raycastHit.Point));
            call.PushVector(ScriptVector.ToNumerics(raycastHit.Normal));
            call.PushNumber(raycastHit.Distance);
            return 4;
        });
    }

    private bool TryRequirePhysics(LuauCall call, string functionName, out int error)
    {
        if (physics is null)
        {
            error = call.Error(functionName + ": no physics world is running.");
            return false;
        }

        error = 0;
        return true;
    }

    private void RegisterParticleApi()
    {
        runtime.Register("particles", "set_enabled", call =>
        {
            if (!TryGetEntityArgument(call, "particles.set_enabled", 1, out Entity entity, out int error))
            {
                return error;
            }

            bool enabled = call.GetBoolean(2);
            GameContext current = RequireContext();
            if (!current.World.TryGetComponent(entity, out ParticleEmitterComponent? emitter))
            {
                return call.Error("particles.set_enabled: entity has no ParticleEmitterComponent.");
            }

            emitter.Enabled = enabled;
            return 0;
        });

        runtime.Register("particles", "set_rate", call =>
        {
            if (!TryGetEntityArgument(call, "particles.set_rate", 1, out Entity entity, out int error))
            {
                return error;
            }

            double rate = call.GetNumber(2);
            if (!double.IsFinite(rate) || rate < 0.0)
            {
                return call.Error("particles.set_rate: rate must be a finite number >= 0.");
            }

            GameContext current = RequireContext();
            if (!current.World.TryGetComponent(entity, out ParticleEmitterComponent? emitter))
            {
                return call.Error("particles.set_rate: entity has no ParticleEmitterComponent.");
            }

            emitter.EmissionRate = rate;
            return 0;
        });
    }

    private void RegisterAudioApi()
    {
        runtime.Register("audio", "play", call =>
        {
            if (!TryRequireAudio(call, "audio.play", out int error))
            {
                return error;
            }

            string clipAssetId = call.GetString(1);
            Vector3? position = null;
            if (call.ArgCount >= 2 && call.GetType(2) != LuauType.Nil)
            {
                NumericsVector3 point = call.GetVector(2);
                position = ScriptVector.ToScene(point);
            }

            AudioClipData clip = resolveClip(clipAssetId);
            SoundHandle handle = audio!.PlayOneShot(clip, position);
            return call.Return(handle.IsNone ? 0.0 : (double)handle.Id);
        });

        runtime.Register("audio", "play_source", call =>
        {
            if (!TryRequireAudio(call, "audio.play_source", out int error))
            {
                return error;
            }

            if (!TryGetEntityArgument(call, "audio.play_source", 1, out Entity entity, out error))
            {
                return error;
            }

            audio!.Play(entity);
            return 0;
        });

        runtime.Register("audio", "stop_source", call =>
        {
            if (!TryRequireAudio(call, "audio.stop_source", out int error))
            {
                return error;
            }

            if (!TryGetEntityArgument(call, "audio.stop_source", 1, out Entity entity, out error))
            {
                return error;
            }

            audio!.Stop(entity);
            return 0;
        });
    }

    private bool TryRequireAudio(LuauCall call, string functionName, out int error)
    {
        if (audio is null)
        {
            error = call.Error(functionName + ": no audio system is running.");
            return false;
        }

        error = 0;
        return true;
    }

    private void RegisterSceneApi()
    {
        runtime.Register("scene", "find", call =>
        {
            string wanted = call.GetString(1);
            GameContext current = RequireContext();
            var matches = new List<(Entity Entity, NameComponent Name)>();
            foreach ((Entity entity, NameComponent name) in current.World.Query<NameComponent>())
            {
                if (name.Value == wanted)
                {
                    matches.Add((entity, name));
                }
            }

            if (matches.Count == 0)
            {
                return call.ReturnNil();
            }

            matches.Sort((first, second) => first.Entity.Id.CompareTo(second.Entity.Id));
            return call.Return((double)matches[0].Entity.Id);
        });

        runtime.Register("scene", "name", call =>
        {
            if (!TryGetEntityArgument(call, "scene.name", 1, out Entity entity, out int error))
            {
                return error;
            }

            GameContext current = RequireContext();
            if (!current.World.TryGetComponent(entity, out NameComponent? name))
            {
                return call.ReturnNil();
            }

            return call.Return(name.Value);
        });

        runtime.Register("scene", "exists", call =>
        {
            if (!TryGetEntityArgument(call, "scene.exists", 1, out Entity entity, out int error))
            {
                return error;
            }

            GameContext current = RequireContext();
            return call.Return(current.World.Entities.Contains(entity));
        });

        runtime.Register("scene", "destroy", call =>
        {
            if (!TryGetEntityArgument(call, "scene.destroy", 1, out Entity entity, out int error))
            {
                return error;
            }

            GameContext current = RequireContext();
            if (current.World.Entities.Contains(entity) && !pendingDestroys.Contains(entity))
            {
                pendingDestroys.Add(entity);
            }

            return 0;
        });

        runtime.Register("scene", "spawn", call =>
        {
            if (assets is null)
            {
                return call.Error("scene.spawn: no asset project is loaded.");
            }

            string prefabArgument = call.GetString(1);
            AssetId prefabId;
            if (AssetId.TryParse(prefabArgument, out AssetId parsed))
            {
                prefabId = parsed;
            }
            else if (assets.TryGetId(prefabArgument, out AssetId pathId))
            {
                prefabId = pathId;
            }
            else
            {
                return call.Error("scene.spawn: asset '" + prefabArgument + "' was not found.");
            }

            if (!assets.TryGetRecord(prefabId, out AssetRecord record))
            {
                return call.Error("scene.spawn: asset '" + prefabArgument + "' was not found.");
            }

            if (record.Type != LuauEngine.Assets.AssetType.Prefab)
            {
                return call.Error("scene.spawn: asset '" + prefabArgument + "' is not a prefab.");
            }

            Vector3? position = null;
            if (call.ArgCount >= 2 && call.GetType(2) != LuauType.Nil)
            {
                System.Numerics.Vector3 vector = call.GetVector(2);
                position = new Vector3(vector.X, vector.Y, vector.Z);
            }

            Vector3? rotation = null;
            if (call.ArgCount >= 3 && call.GetType(3) != LuauType.Nil)
            {
                System.Numerics.Vector3 vector = call.GetVector(3);
                rotation = new Vector3(vector.X, vector.Y, vector.Z);
            }

            PrefabData prefab = assets.Load<PrefabData>(prefabId);
            GameContext current = RequireContext();
            Entity root = SceneWorldFactory.InstantiatePrefab(current.World, prefab.Document, position, rotation);
            return call.Return((double)root.Id);
        });
    }

    private void RegisterStateApi()
    {
        runtime.Register("state", "get", call =>
        {
            string key = call.GetString(1);
            if (!sharedState.TryGetValue(key, out object? value) || value is null)
            {
                return call.ReturnNil();
            }

            return value switch
            {
                double number => call.Return(number),
                string text => call.Return(text),
                bool boolean => call.Return(boolean),
                _ => call.ReturnNil()
            };
        });

        runtime.Register("state", "set", call =>
        {
            string key = call.GetString(1);
            SharedStateChanged?.Invoke(key);
            switch (call.GetType(2))
            {
                case LuauType.Nil:
                    sharedState.Remove(key);
                    break;
                case LuauType.Number:
                    sharedState[key] = call.GetNumber(2);
                    break;
                case LuauType.String:
                    sharedState[key] = call.GetString(2);
                    break;
                case LuauType.Boolean:
                    sharedState[key] = call.GetBoolean(2);
                    break;
                default:
                    return call.Error(
                        "state.set: argument 2 must be a number, string, boolean or nil, got " +
                        TypeName(call.GetType(2)) + ".");
            }

            return 0;
        });
    }

    private void RegisterRenderApi()
    {
        runtime.Register("render", "set_color", call =>
        {
            if (!TryGetEntityArgument(call, "render.set_color", 1, out Entity entity, out int error))
            {
                return error;
            }

            string hex = call.GetString(2);
            if (!TryParseHexColor(hex, out Vector3 color))
            {
                return call.Error("render.set_color: argument 2 must be a '#RRGGBB' color, got '" + hex + "'.");
            }

            GameContext current = RequireContext();
            if (!current.World.Entities.Contains(entity))
            {
                return call.Error("render.set_color: entity " + entity.Id + " does not exist.");
            }

            if (current.World.TryGetComponent(entity, out ColorTintComponent? tint))
            {
                tint.Color = color;
            }
            else
            {
                current.World.AddComponent(entity, new ColorTintComponent { Color = color });
            }

            return 0;
        });
    }

    private void RegisterLogApi()
    {
        runtime.Register("log", "info", call => LogFromScript(call, ScriptLogLevel.Info));
        runtime.Register("log", "warn", call => LogFromScript(call, ScriptLogLevel.Warning));
        runtime.Register("log", "error", call => LogFromScript(call, ScriptLogLevel.Error));
    }

    private int LogFromScript(LuauCall call, ScriptLogLevel level)
    {
        string message = call.GetString(1);
        Log(level, message, currentInstance);
        return 0;
    }

    private static string TypeName(LuauType type)
    {
        return type.ToString().ToLowerInvariant();
    }

    // parses #RRGGBB into 0..1 channels; kept here so Gameplay does not depend on Rendering internals
    private static bool TryParseHexColor(string text, out Vector3 color)
    {
        color = Vector3.One;
        if (text.Length != 7 || text[0] != '#')
        {
            return false;
        }

        bool red = TryParseChannel(text, 1, out double redChannel);
        bool green = TryParseChannel(text, 3, out double greenChannel);
        bool blue = TryParseChannel(text, 5, out double blueChannel);
        if (!red || !green || !blue)
        {
            return false;
        }

        color = new Vector3(redChannel, greenChannel, blueChannel);
        return true;
    }

    private static bool TryParseChannel(string text, int start, out double value)
    {
        value = 0.0;
        ReadOnlySpan<char> digits = text.AsSpan(start, 2);
        bool parsed = int.TryParse(
            digits,
            System.Globalization.NumberStyles.AllowHexSpecifier,
            CultureInfo.InvariantCulture,
            out int channel);
        value = channel / 255.0;
        return parsed;
    }
}
