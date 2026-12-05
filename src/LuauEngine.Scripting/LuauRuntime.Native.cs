using System.Reflection;
using System.Runtime.InteropServices;

namespace LuauEngine.Scripting;

public sealed partial class LuauRuntime
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int HostCallbackDelegate(IntPtr userData, int functionId, IntPtr call);

    private static IntPtr ResolveNativeLibrary(
        string libraryName,
        Assembly assembly,
        DllImportSearchPath? searchPath)
    {
        if (libraryName != "luau_bridge")
        {
            return IntPtr.Zero;
        }

        string? configuredPath = Environment.GetEnvironmentVariable("LUAU_BRIDGE_PATH");
        if (!string.IsNullOrWhiteSpace(configuredPath) && File.Exists(configuredPath))
        {
            return NativeLibrary.Load(configuredPath);
        }

        string[] libraryFileNames =
        {
            "libluau_bridge.dylib",
            "libluau_bridge.so",
            "luau_bridge.dll",
            "libluau_bridge.dll"
        };
        foreach (string fileName in libraryFileNames)
        {
            string outputCandidate = Path.Combine(AppContext.BaseDirectory, fileName);
            if (File.Exists(outputCandidate))
            {
                return NativeLibrary.Load(outputCandidate);
            }
        }

        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        for (int depth = 0; directory != null && depth < 10; depth++)
        {
            string buildDirectory = Path.Combine(directory.FullName, "artifacts", "luau-bridge-build");
            if (Directory.Exists(buildDirectory))
            {
                string? candidate = Directory
                    .EnumerateFiles(buildDirectory, "libluau_bridge.*", SearchOption.AllDirectories)
                    .FirstOrDefault(path =>
                        path.EndsWith(".so", StringComparison.Ordinal) ||
                        path.EndsWith(".dylib", StringComparison.Ordinal) ||
                        path.EndsWith(".dll", StringComparison.Ordinal));
                if (candidate != null)
                {
                    return NativeLibrary.Load(candidate);
                }
            }

            directory = directory.Parent;
        }

        return IntPtr.Zero;
    }

    internal static class NativeMethods
    {
        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr luau_bridge_vm_create(IntPtr hostCallback, IntPtr userData);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void luau_bridge_vm_destroy(IntPtr vm);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int luau_bridge_register_function(
            IntPtr vm,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string? namespaceName,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string functionName,
            int functionId);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void luau_bridge_vm_seal(IntPtr vm);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void luau_bridge_vm_set_call_budget_ms(IntPtr vm, int milliseconds);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int luau_bridge_call_arg_count(IntPtr call);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int luau_bridge_call_arg_type(IntPtr call, int index);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern double luau_bridge_call_arg_number(IntPtr call, int index);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int luau_bridge_call_arg_boolean(IntPtr call, int index);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr luau_bridge_call_arg_string(IntPtr call, int index, out int length);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int luau_bridge_call_arg_vector(
            IntPtr call,
            int index,
            out float x,
            out float y,
            out float z);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void luau_bridge_call_set_error(IntPtr call, byte[] message, int length);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void luau_bridge_call_push_nil(IntPtr call);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void luau_bridge_call_push_boolean(IntPtr call, int value);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void luau_bridge_call_push_number(IntPtr call, double value);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void luau_bridge_call_push_string(IntPtr call, byte[] value, int length);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void luau_bridge_call_push_number_array(
            IntPtr call,
            double[] values,
            int count);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void luau_bridge_call_push_vector(IntPtr call, float x, float y, float z);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int luau_bridge_load_module(
            IntPtr vm,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string chunkName,
            byte[] source,
            out int moduleReference,
            byte[] errorBuffer,
            int errorBufferLength);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int luau_bridge_create_instance(
            IntPtr vm,
            int moduleReference,
            out int instanceReference);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int luau_bridge_instance_set_number(
            IntPtr vm,
            int instanceReference,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string key,
            double value);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int luau_bridge_instance_set_boolean(
            IntPtr vm,
            int instanceReference,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string key,
            int value);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int luau_bridge_instance_set_string(
            IntPtr vm,
            int instanceReference,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string key,
            byte[] value,
            int length);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int luau_bridge_instance_set_vector(
            IntPtr vm,
            int instanceReference,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string key,
            float x,
            float y,
            float z);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int luau_bridge_instance_get_field(
            IntPtr vm,
            int instanceReference,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string key,
            out int type,
            out double number,
            [In, Out] float[] vector,
            byte[] stringBuffer,
            int stringBufferLength,
            out int stringLength);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void luau_bridge_release_ref(IntPtr vm, int reference);

        [DllImport("luau_bridge", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int luau_bridge_call_method(
            IntPtr vm,
            int instanceReference,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string methodName,
            int hasNumberArgument,
            double numberArgument,
            out int called,
            byte[] errorBuffer,
            int errorBufferLength);
    }
}
