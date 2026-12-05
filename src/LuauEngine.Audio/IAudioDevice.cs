using LuauEngine.Scene;

namespace LuauEngine.Audio;

internal interface IAudioDevice : IDisposable
{
    int CreateBuffer(short[] samples, int channels, int sampleRate);

    void DeleteBuffer(int buffer);

    int CreateVoice();

    void DeleteVoice(int voice);

    void AttachBuffer(int voice, int buffer);

    void SetVoicePosition(int voice, Vector3 position);

    void SetVoiceGain(int voice, double gain);

    void SetVoicePitch(int voice, double pitch);

    void SetVoiceLooping(int voice, bool looping);

    void SetVoiceSpatial(int voice, bool spatial, double minDistance, double maxDistance);

    void PlayVoice(int voice);

    void StopVoice(int voice);

    bool IsVoicePlaying(int voice);

    void SetListenerPose(Vector3 position, Vector3 forward, Vector3 up);
}
