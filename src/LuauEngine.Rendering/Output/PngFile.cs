using StbImageWriteSharp;

namespace LuauEngine.Rendering;

public static class PngFile
{
    public static void Write(RenderedFrame frame, string path)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string fullPath = Path.GetFullPath(path);
        string? directory = Path.GetDirectoryName(fullPath);
        if (directory is not null)
        {
            Directory.CreateDirectory(directory);
        }

        using FileStream stream = File.Create(fullPath);
        ImageWriter writer = new();
        writer.WritePng(frame.RgbaPixels, frame.Width, frame.Height, ColorComponents.RedGreenBlueAlpha, stream);
    }
}
