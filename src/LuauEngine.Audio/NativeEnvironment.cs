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

        int result = setenv(name, value, overwrite: 1);
        if (result != 0)
        {
            throw new InvalidOperationException("Could not set native environment variable " + name + ".");
        }
    }

    private static void SetWindowsVariable(string name, string value)
    {
        int result = _putenv(name + "=" + value);
        if (result != 0)
        {
            throw new InvalidOperationException("Could not set native environment variable " + name + ".");
        }
    }

    [DllImport("libc", EntryPoint = "setenv")]
    private static extern int setenv(string name, string value, int overwrite);

    [DllImport("ucrtbase", EntryPoint = "_putenv")]
    private static extern int _putenv(string value);
}
