using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace LuauEngine.Scripting;

public sealed class LuauVirtualMachine : IDisposable
{
    private const int ErrorBufferLength = 2048;

    private IntPtr _state;
    private bool _disposed;

    static LuauVirtualMachine()
    {
        NativeLibrary.SetDllImportResolver(typeof(LuauVirtualMachine).Assembly, ResolveNativeLibrary);
    }

    public LuauVirtualMachine()
    {
        _state = NativeMethods.luau_bridge_create();
        if (_state == IntPtr.Zero)
        {
            throw new InvalidOperationException("Could not create a Luau state.");
        }
    }

    public LuauExecutionResult ExecuteNumber(string source)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(source);

        var error = new StringBuilder(ErrorBufferLength);
        var status = NativeMethods.luau_bridge_execute_number(
            _state,
            source,
            out var number,
            out var hasNumber,
            error,
            error.Capacity);
        var message = error.ToString();
        if (status != 0)
        {
            return new LuauExecutionResult(false, null, message);
        }

        return new LuauExecutionResult(true, hasNumber == 0 ? null : number, null);
    }

    public void SetNumber(string name, double value)
    {
        ThrowIfDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        NativeMethods.luau_bridge_set_number(_state, name, value);
    }

    public LuauOperationResult PrepareNumberScript(string scriptId, string source)
    {
        ThrowIfDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(scriptId);
        ArgumentNullException.ThrowIfNull(source);

        var error = new StringBuilder(ErrorBufferLength);
        var status = NativeMethods.luau_bridge_prepare_number_script(
            _state,
            scriptId,
            source,
            error,
            error.Capacity);
        return status == 0
            ? new LuauOperationResult(true, null)
            : new LuauOperationResult(false, error.ToString());
    }

    public LuauExecutionResult CallNumberScript(string scriptId)
    {
        ThrowIfDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(scriptId);

        var error = new StringBuilder(ErrorBufferLength);
        var status = NativeMethods.luau_bridge_call_number_script(
            _state,
            scriptId,
            out var number,
            out var hasNumber,
            error,
            error.Capacity);
        if (status != 0)
        {
            return new LuauExecutionResult(false, null, error.ToString());
        }

        return new LuauExecutionResult(true, hasNumber == 0 ? null : number, null);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_state != IntPtr.Zero)
        {
            NativeMethods.luau_bridge_destroy(_state);
            _state = IntPtr.Zero;
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private static IntPtr ResolveNativeLibrary(
        string libraryName,
        Assembly assembly,
        DllImportSearchPath? searchPath)
    {
        if (libraryName != "luau_bridge")
        {
            return IntPtr.Zero;
        }

        var configuredPath = Environment.GetEnvironmentVariable("LUAU_BRIDGE_PATH");
        if (!string.IsNullOrWhiteSpace(configuredPath) && File.Exists(configuredPath))
        {
            return NativeLibrary.Load(configuredPath);
        }

        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        for (var depth = 0; directory != null && depth < 10; depth++)
        {
            var buildDirectory = Path.Combine(directory.FullName, "artifacts", "luau-bridge-build");
            if (!Directory.Exists(buildDirectory))
            {
                directory = directory.Parent;
                continue;
            }

            var candidate = Directory
                .EnumerateFiles(buildDirectory, "libluau_bridge.*", SearchOption.AllDirectories)
                .FirstOrDefault(path =>
                    path.EndsWith(".so", StringComparison.Ordinal) ||
                    path.EndsWith(".dylib", StringComparison.Ordinal) ||
                    path.EndsWith(".dll", StringComparison.Ordinal));
            if (candidate != null)
            {
                return NativeLibrary.Load(candidate);
            }

            directory = directory.Parent;
        }

        return IntPtr.Zero;
    }

    private static class NativeMethods
    {
        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr luau_bridge_create();

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void luau_bridge_destroy(IntPtr state);


        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        internal static extern void luau_bridge_set_number(IntPtr state, string name, double value);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        internal static extern int luau_bridge_prepare_number_script(
            IntPtr state,
            string scriptId,
            string source,
            StringBuilder errorBuffer,
            int errorBufferLength);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        internal static extern int luau_bridge_call_number_script(
            IntPtr state,
            string scriptId,
            out double numberResult,
            out int hasNumberResult,
            StringBuilder errorBuffer,
            int errorBufferLength);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        internal static extern int luau_bridge_execute_number(
            IntPtr state,
            string source,
            out double numberResult,
            out int hasNumberResult,
            StringBuilder errorBuffer,
            int errorBufferLength);
    }
}
