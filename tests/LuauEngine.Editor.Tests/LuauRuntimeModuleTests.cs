using LuauEngine.Scripting;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class LuauRuntimeModuleTests
{
    [Fact]
    public void LoadModuleAcceptsATableAndInstancesKeepSelfStateAcrossCalls()
    {
        double captured = 0.0;
        using LuauRuntime runtime = new();
        runtime.Register("test", "capture", call =>
        {
            captured = call.GetNumber(1);
            return 0;
        });
        runtime.Seal();
        const string source = """
            local Counter = {}

            function Counter:start()
                self.total = 1
            end

            function Counter:add(amount)
                self.total = self.total + amount
            end

            function Counter:report()
                test.capture(self.total)
            end

            return Counter
            """;
        using LuauModule module = runtime.LoadModule("assets/scripts/counter.luau", source);
        using LuauInstance instance = runtime.CreateInstance(module);

        Assert.True(runtime.CallMethod(instance, "start"));
        Assert.True(runtime.CallMethod(instance, "add", 2.5));
        Assert.True(runtime.CallMethod(instance, "add", 3.5));
        Assert.True(runtime.CallMethod(instance, "report"));
        Assert.Equal(7.0, captured);
    }

    [Fact]
    public void LoadModuleRejectsANonTableReturnValue()
    {
        using LuauRuntime runtime = CreateSealedRuntime();

        LuauScriptException exception = Assert.Throws<LuauScriptException>(
            () => runtime.LoadModule("assets/scripts/not_a_table.luau", "return 42"));

        Assert.Contains("must return a table", exception.Message);
    }

    [Fact]
    public void CompileErrorsContainTheChunkNameAndLine()
    {
        using LuauRuntime runtime = CreateSealedRuntime();
        const string source = """
            local first = 1
            local =
            """;

        LuauScriptException exception = Assert.Throws<LuauScriptException>(
            () => runtime.LoadModule("assets/scripts/broken.luau", source));

        Assert.Contains("assets/scripts/broken.luau", exception.Message);
        Assert.Contains(":2", exception.Message);
    }

    [Fact]
    public void MissingMethodsReturnFalse()
    {
        using LuauRuntime runtime = CreateSealedRuntime();
        using LuauModule module = runtime.LoadModule("assets/scripts/empty.luau", "return {}");
        using LuauInstance instance = runtime.CreateInstance(module);

        Assert.False(runtime.CallMethod(instance, "missing"));
    }

    [Fact]
    public void MethodErrorsContainChunkLineAndTraceback()
    {
        using LuauRuntime runtime = CreateSealedRuntime();
        const string source = """
            local Broken = {}

            function Broken:start()
                local missing = nil
                return missing.value
            end

            return Broken
            """;
        using LuauModule module = runtime.LoadModule("assets/scripts/broken_method.luau", source);
        using LuauInstance instance = runtime.CreateInstance(module);

        LuauScriptException exception = Assert.Throws<LuauScriptException>(
            () => runtime.CallMethod(instance, "start"));

        Assert.Contains("assets/scripts/broken_method.luau", exception.Message);
        Assert.Contains(":5", exception.Message);
        Assert.Contains("stack:", exception.Message);
    }

    [Fact]
    public void SeededInstanceFieldsAreVisibleAsSelfValues()
    {
        double capturedNumber = 0.0;
        bool capturedBoolean = false;
        string capturedString = string.Empty;
        System.Numerics.Vector3 capturedVector = default;
        using LuauRuntime runtime = new();
        runtime.Register("test", "capture", call =>
        {
            capturedNumber = call.GetNumber(1);
            capturedBoolean = call.GetBoolean(2);
            capturedString = call.GetString(3);
            capturedVector = call.GetVector(4);
            return 0;
        });
        runtime.Seal();
        const string source = """
            local Seeded = {}

            function Seeded:report()
                test.capture(self.speed, self.enabled, self.label, self.offset)
            end

            return Seeded
            """;
        using LuauModule module = runtime.LoadModule("assets/scripts/seeded.luau", source);
        using LuauInstance instance = runtime.CreateInstance(module);
        runtime.SetNumber(instance, "speed", 4.5);
        runtime.SetBoolean(instance, "enabled", true);
        runtime.SetString(instance, "label", "héllo");
        runtime.SetVector(instance, "offset", new System.Numerics.Vector3(1.0f, 2.0f, 3.0f));

        Assert.True(runtime.CallMethod(instance, "report"));
        Assert.Equal(4.5, capturedNumber);
        Assert.True(capturedBoolean);
        Assert.Equal("héllo", capturedString);
        Assert.Equal(new System.Numerics.Vector3(1.0f, 2.0f, 3.0f), capturedVector);
    }

    [Fact]
    public void HandlesAreInvalidAfterRuntimeDispose()
    {
        LuauModule module;
        LuauInstance instance;
        using (LuauRuntime runtime = CreateSealedRuntime())
        {
            module = runtime.LoadModule("assets/scripts/handle.luau", "return {}");
            instance = runtime.CreateInstance(module);
        }

        Assert.Throws<ObjectDisposedException>(() => _ = module.ReferenceForTest());
        Assert.Throws<ObjectDisposedException>(() => _ = instance.ReferenceForTest());
        module.Dispose();
        instance.Dispose();
    }

    [Fact]
    public void ManyCallsRemainStable()
    {
        using LuauRuntime runtime = CreateSealedRuntime();
        const string source = """
            local Worker = {}

            function Worker:step(amount)
                self.total = (self.total or 0) + amount
            end

            return Worker
            """;
        using LuauModule module = runtime.LoadModule("assets/scripts/worker.luau", source);
        using LuauInstance instance = runtime.CreateInstance(module);

        for (int index = 0; index < 10000; index++)
        {
            Assert.True(runtime.CallMethod(instance, "step", 1.0));
        }
    }

    private static LuauRuntime CreateSealedRuntime()
    {
        LuauRuntime runtime = new();
        runtime.Seal();
        return runtime;
    }
}

internal static class LuauHandleTestExtensions
{
    public static int ReferenceForTest(this LuauModule module)
    {
        return module.Reference;
    }

    public static int ReferenceForTest(this LuauInstance instance)
    {
        return instance.Reference;
    }
}
