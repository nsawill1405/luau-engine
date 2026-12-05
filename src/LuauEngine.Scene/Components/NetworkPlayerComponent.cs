namespace LuauEngine.Scene;

// marks a scene object as the per-player template: it never enters the play world itself;
// each joining peer gets a spawned copy owned by that peer
public sealed class NetworkPlayerComponent : EngineComponent
{
    public override EngineComponent Clone()
    {
        return new NetworkPlayerComponent();
    }
}
