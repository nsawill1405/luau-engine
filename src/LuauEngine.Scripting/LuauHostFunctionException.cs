namespace LuauEngine.Scripting;

internal sealed class LuauHostFunctionException : Exception
{
    public LuauHostFunctionException(string message)
        : base(message)
    {
    }
}
