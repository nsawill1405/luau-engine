namespace LuauEngine.StackValidation;

internal sealed record ValidationResult(string Name, bool Passed, string Details)
{
    public static ValidationResult Pass(string name, string details) => new(name, true, details);

    public static ValidationResult Fail(string name, string details) => new(name, false, details);
}
