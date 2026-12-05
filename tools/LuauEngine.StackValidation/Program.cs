using System.Reflection;
using System.Runtime.InteropServices;
using LuauEngine.StackValidation;

NativeLibrary.SetDllImportResolver(Assembly.GetExecutingAssembly(), ResolveNativeLibrary);

var results = new[]
{
    FixedTimestepValidation.Run(),
    VeldridValidation.Run(),
    LuauBridgeValidation.Run(),
    LiteNetLibValidation.Run(),
};

foreach (var result in results)
{
    Console.WriteLine($"{(result.Passed ? "PASS" : "FAIL")} {result.Name}: {result.Details}");
}

return results.All(result => result.Passed) ? 0 : 1;

static IntPtr ResolveNativeLibrary(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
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
        if (Directory.Exists(buildDirectory))
        {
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
        }

        directory = directory.Parent;
    }

    return IntPtr.Zero;
}
