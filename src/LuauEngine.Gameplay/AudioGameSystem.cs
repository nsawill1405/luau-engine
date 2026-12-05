using LuauEngine.Assets;
using LuauEngine.Audio;
using LuauEngine.Runtime;

namespace LuauEngine.Gameplay;

// keeps audio sources and the listener in step with the world once per rendered frame;
// the caller owns and disposes the AudioSystem
public sealed class AudioGameSystem : IGameSystem
{
    private readonly AudioSystem _audio;
    private readonly Func<string, AudioClipData> _resolveClip;

    public AudioGameSystem(AudioSystem audio, Func<string, AudioClipData> resolveClip)
    {
        ArgumentNullException.ThrowIfNull(audio);
        ArgumentNullException.ThrowIfNull(resolveClip);
        _audio = audio;
        _resolveClip = resolveClip;
    }

    public AudioSystem Audio => _audio;

    public void Update(GameContext context, double deltaSeconds)
    {
        _audio.Update(context.World, _resolveClip);
    }
}
