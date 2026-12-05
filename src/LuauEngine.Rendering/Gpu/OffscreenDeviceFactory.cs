using System.Reflection;
using System.Runtime.InteropServices;
using Veldrid;

namespace LuauEngine.Rendering;

internal static class OffscreenDeviceFactory
{
    private static int _linuxCompatibilityRegistered;

    public static GraphicsDevice Create()
    {
        RegisterLinuxVulkanCompatibility();

        GraphicsDeviceOptions options = new(
            debug: false,
            swapchainDepthFormat: null,
            syncToVerticalBlank: false,
            resourceBindingModel: ResourceBindingModel.Improved,
            preferDepthRangeZeroToOne: true,
            preferStandardClipSpaceYDirection: true);

        if (OperatingSystem.IsMacOS())
        {
            return GraphicsDevice.CreateMetal(options);
        }

        return GraphicsDevice.CreateVulkan(options);
    }

    // the vk bindings import "libdl", which only exists as libdl.so.2 on current glibc distros
    private static void RegisterLinuxVulkanCompatibility()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        bool alreadyRegistered = Interlocked.Exchange(ref _linuxCompatibilityRegistered, 1) != 0;
        if (alreadyRegistered)
        {
            return;
        }

        Assembly vulkanAssembly = Assembly.Load("vk");
        NativeLibrary.SetDllImportResolver(vulkanAssembly, ResolveLinuxLibrary);
    }

    private static IntPtr ResolveLinuxLibrary(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (libraryName != "libdl")
        {
            return IntPtr.Zero;
        }

        return NativeLibrary.Load("libdl.so.2");
    }
}
