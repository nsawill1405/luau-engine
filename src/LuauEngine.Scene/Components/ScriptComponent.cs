namespace LuauEngine.Scene;

public sealed class ScriptComponent : EngineComponent
{
    public string ScriptAssetId { get; set; } = string.Empty;

    public override EngineComponent Clone()
    {
        return new ScriptComponent
        {
            ScriptAssetId = ScriptAssetId
        };
    }
}
