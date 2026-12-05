using LuauEngine.Scripting;

namespace LuauEngine.StackValidation;

internal static class LuauBridgeValidation
{
    public static ValidationResult Run()
    {
        try
        {
            using var vm = new LuauVirtualMachine();
            var result = vm.ExecuteNumber("return 6 * 7");
            if (!result.Success || result.Number == null || Math.Abs(result.Number.Value - 42.0) > 0.000001)
            {
                return ValidationResult.Fail(
                    "Luau VM bridge",
                    $"Expected 42, got value {result.Number}, error '{result.Error}'.");
            }

            var errorResult = vm.ExecuteNumber("local =");
            if (errorResult.Success || string.IsNullOrWhiteSpace(errorResult.Error))
            {
                return ValidationResult.Fail(
                    "Luau VM bridge",
                    "Invalid Luau source did not report a compile error.");
            }

            var preparation = vm.PrepareNumberScript(
                "validation_counter",
                "count = (count or 0) + (dt or 0)\nreturn count");
            if (!preparation.Success)
            {
                return ValidationResult.Fail("Luau VM bridge", preparation.Error ?? "Script preparation failed.");
            }

            vm.SetNumber("dt", 0.5);
            vm.CallNumberScript("validation_counter");
            var preparedResult = vm.CallNumberScript("validation_counter");
            var valueMatches = preparedResult.Number != null && Math.Abs(preparedResult.Number.Value - 1.0) < 0.000001;
            if (!preparedResult.Success || !valueMatches)
            {
                return ValidationResult.Fail(
                    "Luau VM bridge",
                    $"Prepared script expected 1, got value {preparedResult.Number}, error '{preparedResult.Error}'.");
            }

            return ValidationResult.Pass(
                "Luau VM bridge",
                $"executed numeric result {result.Number.Value:0.#}; prepared script kept state across calls");
        }
        catch (Exception exception)
        {
            return ValidationResult.Fail("Luau VM bridge", exception.Message);
        }
    }
}
