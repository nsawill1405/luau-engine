using System.Runtime.InteropServices;

namespace LuauEngine.Networking.Steam;

// the steam client library reads its app id with getenv, which never sees Environment.SetEnvironmentVariable on unix
internal static class NativeEnvironment
{
    public static void Set(string name, string value)
    {
        Environment.SetEnvironmentVariable(name, value);
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var result = SetNativeVariable(name, value, 1);
        if (result != 0)
        {
            throw new InvalidOperationException($"Could not set the {name} environment variable.");
        }
    }

    [DllImport("libc", EntryPoint = "setenv")]
    private static extern int SetNativeVariable(string name, string value, int overwrite);
}
