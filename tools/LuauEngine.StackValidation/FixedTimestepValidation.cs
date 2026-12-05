namespace LuauEngine.StackValidation;

internal static class FixedTimestepValidation
{
    public static ValidationResult Run()
    {
        const double fixedDeltaSeconds = 1.0 / 60.0;
        const double speed = 6.0;
        double position = 0.0;
        double accumulator = 0.0;
        var steps = 0;

        foreach (var frameSeconds in new[] { 0.016, 0.031, 0.008, 0.022, 0.019, 0.904 })
        {
            accumulator += frameSeconds;
            while (accumulator + 0.000000001 >= fixedDeltaSeconds)
            {
                position += speed * fixedDeltaSeconds;
                accumulator -= fixedDeltaSeconds;
                steps++;
            }
        }

        var expectedPosition = steps * speed * fixedDeltaSeconds;
        var passed = steps == 60 && Math.Abs(position - expectedPosition) < 0.000001;
        var details = $"{steps} fixed steps, position {position:0.###}";
        return passed
            ? ValidationResult.Pass("Fixed timestep", details)
            : ValidationResult.Fail("Fixed timestep", details);
    }
}
