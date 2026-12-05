using System.Runtime.InteropServices;

namespace LuauEngine.Audio;

internal static class NativeEnvironment
{
    public static void SetVariable(string name, string value)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            SetWindowsVariable(name, value);
            return;
        }

        int result = SetUnixVariable(name, value);
        if (result != 0)
        {
            throw new InvalidOperationException("Could not set native environment variable " + name + ".");
        }
    }

    private static int SetUnixVariable(string name, string value)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            return LinuxSetEnv(name, value, overwrite: 1);
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            return MacSetEnv(name, value, overwrite: 1);
        }

        throw new PlatformNotSupportedException(
            "Native environment variables are implemented only for macOS, Linux, and Windows.");
    }

    private static void SetWindowsVariable(string name, string value)
    {
        int result = _putenv(name + "=" + value);
        if (result != 0)
        {
            throw new InvalidOperationException("Could not set native environment variable " + name + ".");
        }
    }

    [DllImport("libc.so.6", EntryPoint = "setenv")]
    private static extern int LinuxSetEnv(string name, string value, int overwrite);

    [DllImport("libc", EntryPoint = "setenv")]
    private static extern int MacSetEnv(string name, string value, int overwrite);

    [DllImport("ucrtbase", EntryPoint = "_putenv")]
    private static extern int _putenv(string value);
}
