using LuauEngine.Scripting;

namespace LuauEngine.StackValidation;

internal static class LuauBridgeValidation
{
    public static ValidationResult Run()
    {
        try
        {
            double recorded = 0.0;
            using var runtime = new LuauRuntime();
            runtime.Register("validation", "record", call =>
            {
                recorded = call.GetNumber(1);
                return 0;
            });
            runtime.Seal();

            const string source = """
                local Validation = {}

                function Validation:start()
                    self.total = 0
                end

                function Validation:add(value)
                    self.total = self.total + value
                    validation.record(self.total)
                end

                return Validation
                """;
            using LuauModule module = runtime.LoadModule("assets/scripts/validation.luau", source);
            using LuauInstance instance = runtime.CreateInstance(module);
            if (!runtime.CallMethod(instance, "start") ||
                !runtime.CallMethod(instance, "add", 20.0) ||
                !runtime.CallMethod(instance, "add", 22.0))
            {
                return ValidationResult.Fail("Luau VM bridge", "A validation method was missing.");
            }

            if (Math.Abs(recorded - 42.0) > 0.000001)
            {
                return ValidationResult.Fail("Luau VM bridge", $"Expected host value 42, got {recorded}.");
            }

            return ValidationResult.Pass(
                "Luau VM bridge",
                "loaded a module, kept instance state across calls, and sent 42 to a host function");
        }
        catch (Exception exception)
        {
            return ValidationResult.Fail("Luau VM bridge", exception.Message);
        }
    }
}
