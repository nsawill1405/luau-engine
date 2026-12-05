using System.Runtime.InteropServices;
using Silk.NET.Core.Contexts;

namespace LuauEngine.Audio;

internal sealed class OpenAlSoftNativeContext : INativeContext
{
    private readonly IntPtr library;

    public OpenAlSoftNativeContext(string libraryPath)
    {
        library = NativeLibrary.Load(libraryPath);
    }

    public IntPtr GetProcAddress(string procName, int? slot)
    {
        return NativeLibrary.GetExport(library, procName);
    }

    public bool TryGetProcAddress(string procName, out IntPtr procAddress, int? slot)
    {
        return NativeLibrary.TryGetExport(library, procName, out procAddress);
    }

    public void Dispose()
    {
        NativeLibrary.Free(library);
    }
}
