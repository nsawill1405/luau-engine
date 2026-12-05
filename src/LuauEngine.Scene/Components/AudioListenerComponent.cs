namespace LuauEngine.Scene;

public sealed class AudioListenerComponent : EngineComponent
{
    public override EngineComponent Clone()
    {
        return new AudioListenerComponent();
    }
}
