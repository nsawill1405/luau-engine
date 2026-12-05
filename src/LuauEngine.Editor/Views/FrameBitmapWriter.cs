using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using LuauEngine.Rendering;

namespace LuauEngine.Editor.Views;

// copies RGBA renderer frames into a reusable bitmap, replacing it only when the size changes
internal sealed class FrameBitmapWriter : IDisposable
{
    private const int BytesPerPixel = 4;
    private const double DotsPerInch = 96.0;

    private WriteableBitmap? bitmap;

    // the old bitmap is disposed only after the image stops pointing at it
    public void Present(RenderedFrame frame, Image image)
    {
        PixelSize size = new(frame.Width, frame.Height);
        if (bitmap is not null && bitmap.PixelSize == size)
        {
            CopyPixels(frame, bitmap);
            image.InvalidateVisual();
            return;
        }

        WriteableBitmap replacement = new(
            size,
            new Vector(DotsPerInch, DotsPerInch),
            PixelFormats.Rgba8888,
            AlphaFormat.Opaque);
        CopyPixels(frame, replacement);
        WriteableBitmap? previous = bitmap;
        bitmap = replacement;
        image.Source = replacement;
        previous?.Dispose();
    }

    private static void CopyPixels(RenderedFrame frame, WriteableBitmap target)
    {
        using ILockedFramebuffer buffer = target.Lock();
        int packedRowBytes = frame.Width * BytesPerPixel;
        for (int row = 0; row < frame.Height; row++)
        {
            IntPtr destination = buffer.Address + (row * buffer.RowBytes);
            Marshal.Copy(frame.RgbaPixels, row * packedRowBytes, destination, packedRowBytes);
        }
    }

    public void Dispose()
    {
        bitmap?.Dispose();
        bitmap = null;
    }
}
