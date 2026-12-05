using LuauEngine.Rendering;

namespace LuauEngine.StackValidation;

internal static class VeldridValidation
{
    public static ValidationResult Run()
    {
        try
        {
            using var renderer = new VeldridOffscreenRenderer(16, 16);
            var frame = renderer.Render(1.0);
            var firstPixel = frame.RgbaPixels.Take(4).ToArray();
            var passed = firstPixel[2] >= 51 && firstPixel[3] == byte.MaxValue;
            var details =
                $"{renderer.BackendName}, first pixel {firstPixel[0]},{firstPixel[1]},{firstPixel[2]},{firstPixel[3]}";
            return passed
                ? ValidationResult.Pass("Veldrid rendering", details)
                : ValidationResult.Fail("Veldrid rendering", details);
        }
        catch (Exception exception)
        {
            return ValidationResult.Fail("Veldrid rendering", exception.ToString());
        }
    }
}
