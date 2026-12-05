using System.Diagnostics;
using LuauEngine.Scripting;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class LuauRuntimeSandboxTests
{
    [Fact]
    public void DangerousIoAndProcessFunctionsAreAbsent()
    {
        bool ioMissing = false;
        bool osExecuteMissing = false;
        bool requireMissing = false;
        bool loadstringMissing = false;
        using LuauRuntime runtime = new();
        runtime.Register("sandbox", "capture", call =>
        {
            ioMissing = call.GetBoolean(1);
            osExecuteMissing = call.GetBoolean(2);
            requireMissing = call.GetBoolean(3);
            loadstringMissing = call.GetBoolean(4);
            return 0;
        });
        runtime.Seal();
        const string source = """
            local Script = {}

            function Script:inspect()
                sandbox.capture(
                    io == nil,
                    os == nil or os.execute == nil,
                    require == nil,
                    loadstring == nil)
            end

            return Script
            """;
        using LuauModule module = runtime.LoadModule("assets/scripts/sandbox.luau", source);
        using LuauInstance instance = runtime.CreateInstance(module);

        Assert.True(runtime.CallMethod(instance, "inspect"));
        Assert.True(ioMissing);
        Assert.True(osExecuteMissing);
        Assert.True(requireMissing);
        Assert.True(loadstringMissing);
    }

    [Fact]
    public void AssigningTheSharedGlobalTableFailsAfterSeal()
    {
        using LuauRuntime runtime = CreateSealedRuntime();
        const string source = """
            local Script = {}

            function Script:run()
                _G.injected = true
            end

            return Script
            """;
        using LuauModule module = runtime.LoadModule("assets/scripts/global_write.luau", source);
        using LuauInstance instance = runtime.CreateInstance(module);

        Assert.Throws<LuauScriptException>(() => runtime.CallMethod(instance, "run"));
    }

    [Fact]
    public void ModuleGlobalWritesAreIsolatedFromOtherModules()
    {
        bool secondModuleSeesValue = true;
        using LuauRuntime runtime = new();
        runtime.Register("sandbox", "capture", call =>
        {
            secondModuleSeesValue = call.GetBoolean(1);
            return 0;
        });
        runtime.Seal();
        using LuauModule first = runtime.LoadModule(
            "assets/scripts/first_global.luau",
            "shared_value = 42\nreturn {}");
        const string secondSource = """
            local Script = {}

            function Script:inspect()
                sandbox.capture(shared_value ~= nil)
            end

            return Script
            """;
        using LuauModule second = runtime.LoadModule("assets/scripts/second_global.luau", secondSource);
        using LuauInstance instance = runtime.CreateInstance(second);

        Assert.True(runtime.CallMethod(instance, "inspect"));
        Assert.False(secondModuleSeesValue);
    }

    [Fact]
    public void RunawayScriptsAbortInsideTheBudgetAndTheVmRemainsUsable()
    {
        double captured = 0.0;
        using LuauRuntime runtime = new();
        runtime.CallBudget = TimeSpan.FromMilliseconds(20);
        runtime.Register("test", "capture", call =>
        {
            captured = call.GetNumber(1);
            return 0;
        });
        runtime.Seal();
        using LuauModule runawayModule = runtime.LoadModule(
            "assets/scripts/runaway.luau",
            "local Script = {}\nfunction Script:run() while true do end end\nreturn Script");
        using LuauInstance runawayInstance = runtime.CreateInstance(runawayModule);

        long started = Stopwatch.GetTimestamp();
        LuauScriptException exception = Assert.Throws<LuauScriptException>(
            () => runtime.CallMethod(runawayInstance, "run"));
        double elapsedMilliseconds = Stopwatch.GetElapsedTime(started).TotalMilliseconds;

        Assert.Contains("script exceeded its time budget (20 ms)", exception.Message);
        Assert.True(elapsedMilliseconds < 1000, "The runaway script took " + elapsedMilliseconds + " ms.");

        using LuauModule healthyModule = runtime.LoadModule(
            "assets/scripts/after_budget.luau",
            "local Script = {}\nfunction Script:run() test.capture(42) end\nreturn Script");
        using LuauInstance healthyInstance = runtime.CreateInstance(healthyModule);
        Assert.True(runtime.CallMethod(healthyInstance, "run"));
        Assert.Equal(42.0, captured);
    }

    [Fact]
    public void RegistrationFailsAfterSeal()
    {
        using LuauRuntime runtime = CreateSealedRuntime();

        Assert.Throws<InvalidOperationException>(() => runtime.Register("late", "function", _ => 0));
    }

    private static LuauRuntime CreateSealedRuntime()
    {
        LuauRuntime runtime = new();
        runtime.Seal();
        return runtime;
    }
}
