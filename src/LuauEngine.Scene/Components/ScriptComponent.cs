namespace LuauEngine.Scene;

public sealed class ScriptComponent : EngineComponent
{
    public string ScriptAssetId { get; set; } = string.Empty;

    public ScriptRunOn RunOn { get; set; } = ScriptRunOn.Authority;

    public override EngineComponent Clone()
    {
        return new ScriptComponent
        {
            ScriptAssetId = ScriptAssetId,
            RunOn = RunOn
        };
    }
}
