namespace LuauEngine.Scripting;

public sealed class LuauScriptException : Exception
{
    public LuauScriptException(string message)
        : base(message)
    {
    }
}
