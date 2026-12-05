using System.Reflection;
using System.Runtime.InteropServices;
using Steamworks.AnyCPU;

namespace LuauEngine.Networking.Steam;

// the package's own resolver doesn't find runtimes/<rid>/native in a framework-dependent build, so
// this one loads the steam library from there (or next to the assembly) before any Steam call
internal static class SteamNativeResolver
{
    private static readonly object RegistrationLock = new();
    private static bool registered;

    public static void Register()
    {
        lock (RegistrationLock)
        {
            if (registered)
            {
                return;
            }

            NativeLibrary.SetDllImportResolver(typeof(SteamNativeLibraryNameHelper).Assembly, Resolve);
            registered = true;
        }
    }

    // the package marks its p/invoke names with this prefix
    private const string LibraryNamePrefix = "AnyCPU``";

    private static IntPtr Resolve(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        string fileName = ResolveFileName(libraryName);
        string runtimeDirectory = Path.Combine(
            AppContext.BaseDirectory,
            "runtimes",
            RuntimeInformation.RuntimeIdentifier,
            "native");
        string[] candidates =
        {
            Path.Combine(runtimeDirectory, fileName),
            Path.Combine(AppContext.BaseDirectory, fileName)
        };
        foreach (string candidate in candidates)
        {
            if (NativeLibrary.TryLoad(candidate, assembly, searchPath, out IntPtr handle))
            {
                return handle;
            }
        }

        throw new DllNotFoundException(
            "Could not find " + fileName + " in " + runtimeDirectory + " or " + AppContext.BaseDirectory + ".");
    }

    // in 2026.165.2 the package's helper leaves the prefix in place on macOS (it returns
    // libAnyCPU``steam_api.dylib), so the macOS file name is built here; other platforms use the helper
    private static string ResolveFileName(string libraryName)
    {
        if (!OperatingSystem.IsMacOS() || !libraryName.StartsWith(LibraryNamePrefix, StringComparison.Ordinal))
        {
            return SteamNativeLibraryNameHelper.ResolvePlatformBinaryFileName(libraryName);
        }

        string baseName = libraryName.Substring(LibraryNamePrefix.Length);
        return "lib" + baseName + ".dylib";
    }
}
