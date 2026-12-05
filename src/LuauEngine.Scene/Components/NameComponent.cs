namespace LuauEngine.Scene;

public sealed class NameComponent : EngineComponent
{
    public NameComponent(string value)
    {
        Value = value;
    }

    public string Value { get; set; }

    public override EngineComponent Clone()
    {
        return new NameComponent(Value);
    }
}
