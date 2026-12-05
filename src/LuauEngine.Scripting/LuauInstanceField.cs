namespace LuauEngine.Scripting;

// one field read off a script instance; Type mirrors the bridge type ids and only the matching
// payload member is meaningful (string fields can be truncated when they exceed the read buffer)
public readonly record struct LuauInstanceField(
    LuauType Type,
    double Number,
    bool Boolean,
    string? Text,
    System.Numerics.Vector3 Vector)
{
    public static LuauInstanceField Nil { get; } = new(LuauType.Nil, 0.0, false, null, default);
}
