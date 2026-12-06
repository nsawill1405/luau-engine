using LuauEngine.Assets;
using LuauEngine.Audio;
using LuauEngine.Scene;
using LuauEngine.Scripting;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Gameplay;

public sealed partial class ScriptGameSystem
{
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

            double volume = call.ArgCount >= 3 ? call.GetNumber(3) : 1.0;
            double pitch = call.ArgCount >= 4 ? call.GetNumber(4) : 1.0;
            if (!double.IsFinite(volume) || volume < 0.0)
            {
                return call.Error("audio.play: volume must be finite and non-negative.");
            }

            if (!double.IsFinite(pitch) || pitch <= 0.0)
            {
                return call.Error("audio.play: pitch must be finite and positive.");
            }

            AudioClipData clip = resolveClip(clipAssetId);
            SoundHandle handle = audio!.PlayOneShot(clip, position, volume, pitch);
            if (handle.IsNone)
            {
                return call.Return(0.0);
            }

            nextScriptSoundHandle += 1;
            scriptSoundHandles[nextScriptSoundHandle] = handle;
            return call.Return((double)nextScriptSoundHandle);
        });

        runtime.Register("audio", "stop", call =>
        {
            if (!TryRequireAudio(call, "audio.stop", out int error))
            {
                return error;
            }

            int handle = ReadSoundHandle(call, "audio.stop");
            audio!.Stop(FindScriptSoundHandle(handle));
            return 0;
        });

        runtime.Register("audio", "is_playing", call =>
        {
            if (!TryRequireAudio(call, "audio.is_playing", out int error))
            {
                return error;
            }

            int handle = ReadSoundHandle(call, "audio.is_playing");
            return call.Return(audio!.IsPlaying(FindScriptSoundHandle(handle)));
        });

        runtime.Register("audio", "set_volume", call =>
        {
            if (!TryRequireAudio(call, "audio.set_volume", out int error))
            {
                return error;
            }

            int handle = ReadSoundHandle(call, "audio.set_volume");
            double volume = call.GetNumber(2);
            if (!double.IsFinite(volume) || volume < 0.0)
            {
                return call.Error("audio.set_volume: volume must be finite and non-negative.");
            }

            audio!.SetVolume(FindScriptSoundHandle(handle), volume);
            return 0;
        });

        runtime.Register("audio", "set_pitch", call =>
        {
            if (!TryRequireAudio(call, "audio.set_pitch", out int error))
            {
                return error;
            }

            int handle = ReadSoundHandle(call, "audio.set_pitch");
            double pitch = call.GetNumber(2);
            if (!double.IsFinite(pitch) || pitch <= 0.0)
            {
                return call.Error("audio.set_pitch: pitch must be finite and positive.");
            }

            audio!.SetPitch(FindScriptSoundHandle(handle), pitch);
            return 0;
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


    private static int ReadSoundHandle(LuauCall call, string functionName)
    {
        double value = call.GetNumber(1);
        return value > 0.0 ? (int)value : 0;
    }

    private SoundHandle FindScriptSoundHandle(int scriptHandle)
    {
        return scriptSoundHandles.TryGetValue(scriptHandle, out SoundHandle handle)
            ? handle
            : SoundHandle.None;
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

}

