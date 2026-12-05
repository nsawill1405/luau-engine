using Silk.NET.OpenAL;
using LuauEngine.Scene;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Audio;

internal sealed unsafe class OpenAlAudioDevice : IAudioDevice
{
    private readonly ALContext alc;
    private readonly AL al;
    private readonly Device* device;
    // OpenAL Soft context switching is thread-local and the backends do not all tolerate concurrent
    // cross-device calls, so every native call in the process runs under one lock; audio calls are
    // cheap and infrequent, so the serialization never shows up in practice
    private static readonly object NativeLock = new();
    private readonly Context* context;
    private bool disposed;

    public OpenAlAudioDevice(AudioOutput output)
    {
        if (output == AudioOutput.Silent)
        {
            NativeEnvironment.SetVariable("ALSOFT_DRIVERS", "null");
        }

        string libraryPath = OpenAlSoftLibrary.ResolvePath();
        var nativeContext = new OpenAlSoftNativeContext(libraryPath);
        alc = new ALContext(nativeContext);
        al = new AL(nativeContext);
        lock (NativeLock)
        {
            device = alc.OpenDevice(output == AudioOutput.Silent ? "No Output" : "");
        }

        if (device == null)
        {
            throw new InvalidOperationException("OpenAL did not open the requested audio device.");
        }

        context = alc.CreateContext(device, null);
        if (context == null)
        {
            alc.CloseDevice(device);
            throw new InvalidOperationException("OpenAL did not create an audio context.");
        }

        lock (NativeLock)
        {
            if (!alc.MakeContextCurrent(context))
            {
                alc.DestroyContext(context);
                alc.CloseDevice(device);
                throw new InvalidOperationException("OpenAL did not make its audio context current.");
            }

            al.DistanceModel(DistanceModel.InverseDistanceClamped);
            RequireNoError("initialize OpenAL");
        }
    }

    public int CreateBuffer(short[] samples, int channels, int sampleRate)
    {
        lock (NativeLock)
        {
            alc.MakeContextCurrent(context);
            uint buffer = al.GenBuffer();
            BufferFormat format = channels == 1 ? BufferFormat.Mono16 : BufferFormat.Stereo16;
            al.BufferData(buffer, format, samples, sampleRate);
            RequireNoError("create an audio buffer");
            return checked((int)buffer);
        }
    }

    public void DeleteBuffer(int buffer)
    {
        lock (NativeLock)
        {
            alc.MakeContextCurrent(context);
            al.DeleteBuffer((uint)buffer);
        }
    }

    public int CreateVoice()
    {
        lock (NativeLock)
        {
            alc.MakeContextCurrent(context);
            uint source = al.GenSource();
            RequireNoError("create an audio voice");
            return checked((int)source);
        }
    }

    public void DeleteVoice(int voice)
    {
        lock (NativeLock)
        {
            alc.MakeContextCurrent(context);
            al.DeleteSource((uint)voice);
        }
    }

    public void AttachBuffer(int voice, int buffer)
    {
        lock (NativeLock)
        {
            alc.MakeContextCurrent(context);
            al.SetSourceProperty((uint)voice, SourceInteger.Buffer, (uint)buffer);
            RequireNoError("attach an audio buffer");
        }
    }

    public void SetVoicePosition(int voice, Vector3 position)
    {
        lock (NativeLock)
        {
            alc.MakeContextCurrent(context);
            al.SetSourceProperty((uint)voice, SourceVector3.Position, ToNumerics(OpenAlSpace.ToOpenAl(position)));
        }
    }

    public void SetVoiceGain(int voice, double gain)
    {
        lock (NativeLock)
        {
            alc.MakeContextCurrent(context);
            al.SetSourceProperty((uint)voice, SourceFloat.Gain, (float)gain);
        }
    }

    public void SetVoicePitch(int voice, double pitch)
    {
        lock (NativeLock)
        {
            alc.MakeContextCurrent(context);
            al.SetSourceProperty((uint)voice, SourceFloat.Pitch, (float)pitch);
        }
    }

    public void SetVoiceLooping(int voice, bool looping)
    {
        lock (NativeLock)
        {
            alc.MakeContextCurrent(context);
            al.SetSourceProperty((uint)voice, SourceBoolean.Looping, looping);
        }
    }

    public void SetVoiceSpatial(int voice, bool spatial, double minDistance, double maxDistance)
    {
        lock (NativeLock)
        {
            alc.MakeContextCurrent(context);
            al.SetSourceProperty((uint)voice, SourceBoolean.SourceRelative, !spatial);
            al.SetSourceProperty((uint)voice, SourceFloat.ReferenceDistance, (float)minDistance);
            al.SetSourceProperty((uint)voice, SourceFloat.MaxDistance, (float)maxDistance);
            al.SetSourceProperty((uint)voice, SourceFloat.RolloffFactor, 1.0f);
        }
    }

    public void PlayVoice(int voice)
    {
        lock (NativeLock)
        {
            alc.MakeContextCurrent(context);
            al.SourcePlay((uint)voice);
            RequireNoError("play an audio voice");
        }
    }

    public void StopVoice(int voice)
    {
        lock (NativeLock)
        {
            alc.MakeContextCurrent(context);
            al.SourceStop((uint)voice);
        }
    }

    public bool IsVoicePlaying(int voice)
    {
        lock (NativeLock)
        {
            alc.MakeContextCurrent(context);
            al.GetSourceProperty((uint)voice, GetSourceInteger.SourceState, out int state);
            return (SourceState)state == SourceState.Playing;
        }
    }

    public void SetListenerPose(Vector3 position, Vector3 forward, Vector3 up)
    {
        lock (NativeLock)
        {
            alc.MakeContextCurrent(context);
            Vector3 openAlPosition = OpenAlSpace.ToOpenAl(position);
            Vector3 openAlForward = OpenAlSpace.ToOpenAl(forward);
            Vector3 openAlUp = OpenAlSpace.ToOpenAl(up);
            al.SetListenerProperty(ListenerVector3.Position, ToNumerics(openAlPosition));
            float[] orientation =
            {
                (float)openAlForward.X,
                (float)openAlForward.Y,
                (float)openAlForward.Z,
                (float)openAlUp.X,
                (float)openAlUp.Y,
                (float)openAlUp.Z
            };
            fixed (float* orientationPointer = orientation)
            {
                al.SetListenerProperty(ListenerFloatArray.Orientation, orientationPointer);
            }
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        lock (NativeLock)
        {
            alc.MakeContextCurrent((Context*)null);
            alc.DestroyContext(context);
            alc.CloseDevice(device);
        }

        disposed = true;
    }

    private void RequireNoError(string operation)
    {
        AudioError error = al.GetError();
        if (error != AudioError.NoError)
        {
            throw new InvalidOperationException("OpenAL failed to " + operation + ": " + error + ".");
        }
    }

    private static NumericsVector3 ToNumerics(Vector3 vector)
    {
        return new NumericsVector3((float)vector.X, (float)vector.Y, (float)vector.Z);
    }
}
