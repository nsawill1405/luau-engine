using System.Runtime.InteropServices;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace LuauEngine.Editor.Tests;

internal static class FramePixels
{
    private const int BytesPerPixel = 4;

    public static int CountDistinctColors(WriteableBitmap frame)
    {
        using ILockedFramebuffer buffer = frame.Lock();
        int rowLength = buffer.Size.Width * BytesPerPixel;
        byte[] row = new byte[rowLength];
        HashSet<int> colors = new();
        for (int y = 0; y < buffer.Size.Height; y += 1)
        {
            IntPtr rowStart = buffer.Address + (y * buffer.RowBytes);
            Marshal.Copy(rowStart, row, 0, rowLength);
            for (int offset = 0; offset < rowLength; offset += BytesPerPixel)
            {
                int color = BitConverter.ToInt32(row, offset);
                colors.Add(color);
            }
        }

        return colors.Count;
    }
}
