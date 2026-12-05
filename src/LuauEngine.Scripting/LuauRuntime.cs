using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace LuauEngine.Scripting;

public sealed partial class LuauRuntime : IDisposable
{
    private const int ErrorBufferLength = 4096;
    private const int PrintFunctionId = 0;

    private readonly object sync = new();
    private readonly Dictionary<int, RegisteredHostFunction> hostFunctions = new();
    private readonly HashSet<ILuauRuntimeHandle> handles = new();
    private readonly HostCallbackDelegate hostCallbackDelegate;
    private readonly IntPtr hostCallbackPointer;
    private IntPtr vm;
    private bool disposed;
    private bool sealedForScripts;
    private int nextFunctionId = 1;
    private TimeSpan callBudget = TimeSpan.FromMilliseconds(20);

    static LuauRuntime()
    {
        NativeLibrary.SetDllImportResolver(typeof(LuauRuntime).Assembly, ResolveNativeLibrary);
    }

    public LuauRuntime()
    {
        hostCallbackDelegate = InvokeHostFunction;
        hostCallbackPointer = Marshal.GetFunctionPointerForDelegate(hostCallbackDelegate);
        vm = NativeMethods.luau_bridge_vm_create(hostCallbackPointer, IntPtr.Zero);
        if (vm == IntPtr.Zero)
        {
            throw new InvalidOperationException("Could not create a Luau VM.");
        }

        try
        {
            RegisterNativeFunction(null, "print", PrintFunctionId);
            hostFunctions[PrintFunctionId] = new RegisteredHostFunction("print", PrintToEvent);
        }
        catch
        {
            NativeMethods.luau_bridge_vm_destroy(vm);
            vm = IntPtr.Zero;
            throw;
        }
    }

    public event Action<string>? Printed;

    public TimeSpan CallBudget
    {
        get => callBudget;
        set
        {
            if (value.TotalMilliseconds < 1 || value.TotalMilliseconds > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    value,
                    "The call budget must be at least one millisecond.");
            }

            lock (sync)
            {
                ThrowIfDisposed();
                NativeMethods.luau_bridge_vm_set_call_budget_ms(vm, (int)Math.Ceiling(value.TotalMilliseconds));
                callBudget = value;
            }
        }
    }

    public void Register(string? namespaceName, string name, LuauHostFunction function)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(function);

        lock (sync)
        {
            ThrowIfDisposed();
            if (sealedForScripts)
            {
                throw new InvalidOperationException("Luau functions must be registered before the runtime is sealed.");
            }

            int functionId = nextFunctionId++;
            string displayName = string.IsNullOrWhiteSpace(namespaceName) ? name : namespaceName + "." + name;
            RegisterNativeFunction(namespaceName, name, functionId);
            hostFunctions[functionId] = new RegisteredHostFunction(displayName, function);
        }
    }

    public void Seal()
    {
        lock (sync)
        {
            ThrowIfDisposed();
            if (sealedForScripts)
            {
                return;
            }

            NativeMethods.luau_bridge_vm_seal(vm);
            sealedForScripts = true;
        }
    }

    public void Dispose()
    {
        lock (sync)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            foreach (ILuauRuntimeHandle handle in handles)
            {
                handle.Invalidate();
            }

            handles.Clear();
            if (vm != IntPtr.Zero)
            {
                NativeMethods.luau_bridge_vm_destroy(vm);
                vm = IntPtr.Zero;
            }
        }
    }

    internal void ReleaseReference(int reference)
    {
        lock (sync)
        {
            if (!disposed && vm != IntPtr.Zero)
            {
                NativeMethods.luau_bridge_release_ref(vm, reference);
            }
        }
    }

    private void RegisterNativeFunction(string? namespaceName, string name, int functionId)
    {
        int registered = NativeMethods.luau_bridge_register_function(vm, namespaceName, name, functionId);
        if (registered == 0)
        {
            throw new InvalidOperationException("Could not register Luau host function " + name + ".");
        }
    }

    private int PrintToEvent(LuauCall call)
    {
        var parts = new List<string>();
        for (int index = 1; index <= call.ArgCount; index++)
        {
            parts.Add(FormatPrintedValue(call, index));
        }

        Printed?.Invoke(string.Join("\t", parts));
        return 0;
    }

    private static string FormatPrintedValue(LuauCall call, int index)
    {
        return call.GetType(index) switch
        {
            LuauType.Nil => "nil",
            LuauType.Boolean => call.GetBoolean(index) ? "true" : "false",
            LuauType.Number => call.GetNumber(index).ToString(System.Globalization.CultureInfo.InvariantCulture),
            LuauType.String => call.GetString(index),
            LuauType.Vector => call.GetVector(index).ToString(),
            LuauType type => type.ToString().ToLowerInvariant()
        };
    }

    private int InvokeHostFunction(IntPtr userData, int functionId, IntPtr callHandle)
    {
        RegisteredHostFunction? function;
        lock (sync)
        {
            hostFunctions.TryGetValue(functionId, out function);
        }

        if (function == null)
        {
            return -1;
        }

        var call = new LuauCall(callHandle, function.DisplayName);
        try
        {
            return function.Function(call);
        }
        catch (LuauHostFunctionException exception)
        {
            return call.Error(exception.Message);
        }
        catch (Exception exception)
        {
            return call.Error(function.DisplayName + " host function failed: " + exception.Message);
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
    }

    private void ThrowIfNotSealed()
    {
        if (!sealedForScripts)
        {
            throw new InvalidOperationException("Seal the Luau runtime before loading scripts.");
        }
    }

    private static byte[] CreateErrorBuffer()
    {
        return new byte[ErrorBufferLength];
    }

    private static byte[] NullTerminatedUtf8(string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        Array.Resize(ref bytes, bytes.Length + 1);
        return bytes;
    }

    private static string ReadError(byte[] errorBuffer)
    {
        int length = Array.IndexOf(errorBuffer, (byte)0);
        if (length < 0)
        {
            length = errorBuffer.Length;
        }

        return Encoding.UTF8.GetString(errorBuffer, 0, length);
    }

    private sealed record RegisteredHostFunction(string DisplayName, LuauHostFunction Function);
}
