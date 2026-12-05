namespace LuauEngine.Rendering;

public sealed class RenderedFrame
{
    public RenderedFrame(int width, int height, byte[] rgbaPixels)
    {
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        ArgumentNullException.ThrowIfNull(rgbaPixels);
        if (rgbaPixels.Length != width * height * 4)
        {
            throw new ArgumentException("RGBA pixel data does not match the frame size.", nameof(rgbaPixels));
        }

        Width = width;
        Height = height;
        RgbaPixels = rgbaPixels;
    }

    public int Width { get; }

    public int Height { get; }

    public byte[] RgbaPixels { get; }
}
