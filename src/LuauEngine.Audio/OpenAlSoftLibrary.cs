using System.Runtime.InteropServices;

namespace LuauEngine.Audio;

internal static class OpenAlSoftLibrary
{
    public static string ResolvePath()
    {
        string baseDirectory = AppContext.BaseDirectory;
        string libraryName = GetLibraryName();
        var candidates = new List<string>();
        string runtimeIdentifier = RuntimeInformation.RuntimeIdentifier;
        if (!string.IsNullOrWhiteSpace(runtimeIdentifier))
        {
            candidates.Add(GetRuntimePath(baseDirectory, runtimeIdentifier, libraryName));
        }

        string? portableRuntimeIdentifier = GetPortableRuntimeIdentifier();
        if (portableRuntimeIdentifier != null && portableRuntimeIdentifier != runtimeIdentifier)
        {
            candidates.Add(GetRuntimePath(baseDirectory, portableRuntimeIdentifier, libraryName));
        }

        candidates.Add(Path.Combine(baseDirectory, libraryName));
        foreach (string candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException(
            "Could not find the bundled OpenAL Soft library. Tried: " + string.Join(", ", candidates) + ".");
    }

    private static string GetRuntimePath(string baseDirectory, string runtimeIdentifier, string libraryName)
    {
        return Path.Combine(baseDirectory, "runtimes", runtimeIdentifier, "native", libraryName);
    }

    private static string GetLibraryName()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return "soft_oal.dll";
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            return "libopenal.dylib";
        }

        return "libopenal.so";
    }

    private static string? GetPortableRuntimeIdentifier()
    {
        string? operatingSystem = null;
        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            operatingSystem = "osx";
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            operatingSystem = "linux";
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            operatingSystem = "win";
        }

        if (operatingSystem == null)
        {
            return null;
        }

        string? architecture = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X64 => "x64",
            Architecture.Arm64 => "arm64",
            Architecture.X86 when operatingSystem == "win" => "x86",
            _ => null
        };
        if (architecture == null)
        {
            return null;
        }

        return operatingSystem + "-" + architecture;
    }
}
