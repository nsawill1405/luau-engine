using System.Numerics;
using LuauEngine.Scripting;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class LuauRuntimeHostFunctionTests
{
    [Fact]
    public void NamespacedAndGlobalHostFunctionsRoundTripValuesAndMultipleReturns()
    {
        double capturedNumber = 0.0;
        bool capturedBoolean = false;
        string capturedString = string.Empty;
        Vector3 capturedVector = default;
        double capturedGlobal = 0.0;
        using LuauRuntime runtime = new();
        runtime.Register("test", "echo", call =>
        {
            double number = call.GetNumber(1);
            bool boolean = call.GetBoolean(2);
            string text = call.GetString(3);
            Vector3 vector = call.GetVector(4);
            call.PushNumber(number + 1.0);
            call.PushBoolean(!boolean);
            call.PushString(text + "!");
            call.PushVector(vector + Vector3.One);
            return 4;
        });
        runtime.Register("test", "capture", call =>
        {
            capturedNumber = call.GetNumber(1);
            capturedBoolean = call.GetBoolean(2);
            capturedString = call.GetString(3);
            capturedVector = call.GetVector(4);
            return 0;
        });
        runtime.Register(null, "global_answer", call => call.Return(42.0));
        runtime.Register("test", "capture_global", call =>
        {
            capturedGlobal = call.GetNumber(1);
            return 0;
        });
        runtime.Seal();
        const string source = """
            local RoundTrip = {}

            function RoundTrip:run()
                local number, boolean, text, vector = test.echo(41.0, true, "héllo", vector.create(1, 2, 3))
                test.capture(number, boolean, text, vector)
                test.capture_global(global_answer())
            end

            return RoundTrip
            """;
        using LuauModule module = runtime.LoadModule("assets/scripts/round_trip.luau", source);
        using LuauInstance instance = runtime.CreateInstance(module);

        Assert.True(runtime.CallMethod(instance, "run"));
        Assert.Equal(42.0, capturedNumber);
        Assert.False(capturedBoolean);
        Assert.Equal("héllo!", capturedString);
        Assert.Equal(new Vector3(2.0f, 3.0f, 4.0f), capturedVector);
        Assert.Equal(42.0, capturedGlobal);
    }

    [Fact]
    public void TypeErrorsUseTheHostFunctionNameAndArgumentIndex()
    {
        using LuauRuntime runtime = new();
        runtime.Register("transform", "set_position", call =>
        {
            _ = call.GetVector(2);
            return 0;
        });
        runtime.Seal();
        const string source = """
            local Script = {}

            function Script:run()
                transform.set_position(nil, "wrong")
            end

            return Script
            """;
        using LuauModule module = runtime.LoadModule("assets/scripts/type_error.luau", source);
        using LuauInstance instance = runtime.CreateInstance(module);

        LuauScriptException exception = Assert.Throws<LuauScriptException>(
            () => runtime.CallMethod(instance, "run"));

        Assert.Contains("transform.set_position: argument 2 must be a vector, got string", exception.Message);
    }

    [Fact]
    public void CSharpExceptionsBecomeLuaErrorsAndTheVmSurvives()
    {
        double captured = 0.0;
        using LuauRuntime runtime = new();
        runtime.Register("test", "throw", _ => throw new InvalidOperationException("broken host"));
        runtime.Register("test", "capture", call =>
        {
            captured = call.GetNumber(1);
            return 0;
        });
        runtime.Seal();
        const string failingSource = """
            local Script = {}

            function Script:run()
                test.throw()
            end

            return Script
            """;
        using LuauModule failingModule = runtime.LoadModule("assets/scripts/throwing.luau", failingSource);
        using LuauInstance failingInstance = runtime.CreateInstance(failingModule);

        LuauScriptException exception = Assert.Throws<LuauScriptException>(
            () => runtime.CallMethod(failingInstance, "run"));
        Assert.Contains("test.throw host function failed: broken host", exception.Message);

        const string healthySource = """
            local Healthy = {}

            function Healthy:run()
                test.capture(42)
            end

            return Healthy
            """;
        using LuauModule healthyModule = runtime.LoadModule("assets/scripts/healthy.luau", healthySource);
        using LuauInstance healthyInstance = runtime.CreateInstance(healthyModule);
        Assert.True(runtime.CallMethod(healthyInstance, "run"));
        Assert.Equal(42.0, captured);
    }

    [Fact]
    public void OptionalArgumentHelpersUseDefaultsForMissingAndNilArguments()
    {
        double missingNumber = 0.0;
        double nilNumber = 0.0;
        string missingString = string.Empty;
        using LuauRuntime runtime = new();
        runtime.Register("test", "check", call =>
        {
            if (call.ArgCount == 0)
            {
                missingNumber = call.GetNumberOr(1, 7.0);
                missingString = call.GetStringOr(2, "fallback");
            }
            else
            {
                nilNumber = call.GetNumberOr(1, 8.0);
            }

            return 0;
        });
        runtime.Seal();
        const string source = """
            local Script = {}

            function Script:missing()
                test.check()
            end

            function Script:nilArgument()
                test.check(nil)
            end

            return Script
            """;
        using LuauModule module = runtime.LoadModule("assets/scripts/optional_args.luau", source);
        using LuauInstance instance = runtime.CreateInstance(module);

        runtime.CallMethod(instance, "missing");
        runtime.CallMethod(instance, "nilArgument");

        Assert.Equal(7.0, missingNumber);
        Assert.Equal(8.0, nilNumber);
        Assert.Equal("fallback", missingString);
    }

    [Fact]
    public void PrintRoutesToTheRuntimeEvent()
    {
        var lines = new List<string>();
        using LuauRuntime runtime = new();
        runtime.Printed += lines.Add;
        runtime.Seal();
        const string source = """
            local Script = {}

            function Script:run()
                print("héllo", 42, true)
            end

            return Script
            """;
        using LuauModule module = runtime.LoadModule("assets/scripts/print.luau", source);
        using LuauInstance instance = runtime.CreateInstance(module);

        Assert.True(runtime.CallMethod(instance, "run"));
        Assert.Equal(new[] { "héllo\t42\ttrue" }, lines);
    }
}
