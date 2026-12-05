using System.Reflection;
using System.Runtime.InteropServices;
using Veldrid;

namespace LuauEngine.StackValidation;

internal static class VeldridValidation
{
    private const uint Width = 16;
    private const uint Height = 16;

    public static ValidationResult Run()
    {
        try
        {
            RegisterLinuxVulkanCompatibility();

            var options = new GraphicsDeviceOptions(
                debug: false,
                swapchainDepthFormat: null,
                syncToVerticalBlank: false,
                resourceBindingModel: ResourceBindingModel.Improved,
                preferDepthRangeZeroToOne: true,
                preferStandardClipSpaceYDirection: true);

            using var device = OperatingSystem.IsMacOS()
                ? GraphicsDevice.CreateMetal(options)
                : GraphicsDevice.CreateVulkan(options);
            var factory = device.ResourceFactory;
            using var colorTarget = factory.CreateTexture(TextureDescription.Texture2D(
                Width,
                Height,
                mipLevels: 1,
                arrayLayers: 1,
                PixelFormat.R8_G8_B8_A8_UNorm,
                TextureUsage.RenderTarget));
            using var stagingTexture = factory.CreateTexture(TextureDescription.Texture2D(
                Width,
                Height,
                mipLevels: 1,
                arrayLayers: 1,
                PixelFormat.R8_G8_B8_A8_UNorm,
                TextureUsage.Staging));
            using var framebuffer = factory.CreateFramebuffer(new FramebufferDescription(null, colorTarget));
            using var flushTexture = factory.CreateTexture(TextureDescription.Texture2D(
                1,
                1,
                mipLevels: 1,
                arrayLayers: 1,
                PixelFormat.R8_G8_B8_A8_UNorm,
                TextureUsage.RenderTarget));
            using var flushFramebuffer = factory.CreateFramebuffer(new FramebufferDescription(null, flushTexture));
            using var commands = factory.CreateCommandList();

            commands.Begin();
            commands.SetFramebuffer(framebuffer);
            commands.ClearColorTarget(0, new RgbaFloat(1f, 0.5f, 0f, 1f));
            // Veldrid queues the clear until a render pass starts; switching framebuffers flushes it.
            commands.SetFramebuffer(flushFramebuffer);
            commands.CopyTexture(colorTarget, stagingTexture);
            commands.End();
            device.SubmitCommands(commands);
            device.WaitForIdle();

            var mapped = device.Map(stagingTexture, MapMode.Read);
            var firstPixel = new byte[4];
            Marshal.Copy(mapped.Data, firstPixel, 0, firstPixel.Length);
            device.Unmap(stagingTexture);

            var passed = firstPixel[0] == byte.MaxValue && firstPixel[3] == byte.MaxValue;
            var details =
                $"{device.BackendType}, first pixel {firstPixel[0]},{firstPixel[1]},{firstPixel[2]},{firstPixel[3]}";
            return passed
                ? ValidationResult.Pass("Veldrid rendering", details)
                : ValidationResult.Fail("Veldrid rendering", details);
        }
        catch (Exception exception)
        {
            return ValidationResult.Fail("Veldrid rendering", exception.ToString());
        }
    }

    private static void RegisterLinuxVulkanCompatibility()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        var vulkanAssembly = Assembly.Load("vk");
        NativeLibrary.SetDllImportResolver(vulkanAssembly, (libraryName, assembly, searchPath) =>
        {
            if (libraryName != "libdl")
            {
                return IntPtr.Zero;
            }

            return NativeLibrary.Load("libdl.so.2");
        });
    }
}
